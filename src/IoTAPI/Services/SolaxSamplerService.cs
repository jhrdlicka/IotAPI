using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using iot.Models;
using iot.Repository;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json.Linq;

namespace iot.Services
{
    public class SolaxSamplerResult
    {
        public bool success { get; set; }
        public int saved { get; set; }
        public int skipped { get; set; }
        public int errors { get; set; }
        public DateTime timestamp { get; set; }
        public int masterDevicesFound { get; set; }
        public int solaxDevicesFound { get; set; }
        public int sampleDevicesFound { get; set; }
        public List<string> messages { get; set; } = new List<string>();
    }

    public class SolaxSamplerService
    {
        private readonly SolaxService _solax;
        private readonly DBContext _db;
        private readonly IHubContext<ServerUpdateHub> _hub;

        public SolaxSamplerService(SolaxService solax, DBContext db, IHubContext<ServerUpdateHub> hub)
        {
            _solax = solax;
            _db = db;
            _hub = hub;
        }

        public async Task<SolaxSamplerResult> SaveSamplesAsync()
        {
            var result = new SolaxSamplerResult
            {
                timestamp = DateTime.UtcNow
            };

            var sampleRepo = new iot_sampleRepository(_db, _hub);

            // 1. Find all SOLAX master devices
            var masterDevices = await _db.iot_device
                .Where(d => d.code == "SOLAX")
                .ToListAsync();

            if (!masterDevices.Any())
            {
                result.success = true;
                return result;
            }

            result.masterDevicesFound = masterDevices.Count;

            foreach (var master in masterDevices)
            {
                // 2. Find sub-devices of this master with code SOLAX.<deviceType>.<sn>
                var deviceChildren = await _db.iot_device
                    .Where(d => d.masterdeviceid == master.id)
                    .ToListAsync();

                var solaxDevices = deviceChildren
                    .Select(d => new { device = d, parts = ParseDeviceCode(d.code) })
                    .Where(x => x.parts != null && x.parts.Length == 3)
                    .ToList();

                result.solaxDevicesFound += solaxDevices.Count;

                foreach (var sd in solaxDevices)
                {
                    var deviceType = sd.parts[1];
                    var sn = sd.parts[2];

                    if (!int.TryParse(deviceType, out var deviceTypeInt))
                    {
                        result.skipped++;
                        continue;
                    }

                    // 3. Call SolaX realtime for this device
                    JObject realtimeResponse;
                    try
                    {
                        realtimeResponse = await _solax.GetDeviceRealtimeAsync(sn, deviceTypeInt, 1, null);
                    }
                    catch (Exception ex)
                    {
                        result.errors++;
                        result.messages.Add($"Error fetching realtime for {sd.device.code}: {ex.Message}");
                        continue;
                    }

                    // 4. Extract result object for this SN from the response
                    var resultToken = realtimeResponse["result"];
                    JObject deviceData = FindDeviceDataBySn(resultToken, sn);

                    if (deviceData == null)
                    {
                        result.skipped++;
                        result.messages.Add($"No result data found for sn={sn} in realtime response.");
                        continue;
                    }

                    // 5. Find sample sub-devices: SOLAX.<deviceType>.<sn>.<resultKey>
                    var sampleDevices = await _db.iot_device
                        .Where(d => d.masterdeviceid == sd.device.id)
                        .ToListAsync();

                    var sampleDefs = sampleDevices
                        .Select(d => new { device = d, parts = ParseDeviceCode(d.code) })
                        .Where(x => x.parts != null && x.parts.Length == 4
                            && x.parts[1] == deviceType
                            && x.parts[2] == sn)
                        .ToList();

                    result.sampleDevicesFound += sampleDefs.Count;

                    // 6. For each sample device, extract value and save
                    foreach (var def in sampleDefs)
                    {
                        var resultKey = def.parts[3];
                        var valueToken = FindValueInDeviceData(deviceData, resultKey);

                        if (valueToken == null || !TryParseDecimal(valueToken, out var decimalValue))
                        {
                            result.skipped++;
                            continue;
                        }

                        var sample = new iot_sample
                        {
                            timestamp = result.timestamp,
                            value = decimalValue
                        };

                        try
                        {
                            var saved = await sampleRepo.Postiot_sample_devicecode(def.device.code, sample, true);
                            if (saved?.Value != null)
                                result.saved++;
                            else
                                result.skipped++;
                        }
                        catch (Exception ex)
                        {
                            result.errors++;
                            result.messages.Add($"Error saving sample for {def.device.code}: {ex.Message}");
                        }
                    }
                }
            }

            result.success = result.errors == 0;
            return result;
        }

        // Parses "SOLAX.1.6S58AIB13AC113.batterySOC" → ["SOLAX","1","6S58AIB13AC113","batterySOC"]
        private static string[] ParseDeviceCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;

            var parts = code.Split('.');
            if (parts.Length < 2 || parts[0] != "SOLAX")
                return null;

            return parts;
        }

        // Finds the device data object for a given SN in SolaX realtime response
        private static JObject FindDeviceDataBySn(JToken resultToken, string sn)
        {
            if (resultToken == null)
                return null;

            // Try direct array first (before string-keyed access to avoid JArray/string index error)
            if (resultToken is JArray arr)
                return arr
                    .OfType<JObject>()
                    .FirstOrDefault(o => MatchesSn(o, sn));

            if (resultToken is JObject obj)
            {
                // Try { "datas": [...] } or { "data": [...] }
                var datasToken = obj["datas"] ?? obj["data"];
                if (datasToken is JArray datasArray)
                    return datasArray
                        .OfType<JObject>()
                        .FirstOrDefault(o => MatchesSn(o, sn));

                // Try object keyed by SN
                if (obj[sn] is JObject snObj)
                    return snObj;

                // Maybe the result itself is the device data
                if (MatchesSn(obj, sn))
                    return obj;
            }

            return null;
        }

        private static bool MatchesSn(JObject o, string sn)
        {
            // SolaX API uses "deviceSn" or "sn" depending on endpoint
            return string.Equals(o["deviceSn"]?.ToString(), sn, StringComparison.OrdinalIgnoreCase)
                || string.Equals(o["sn"]?.ToString(), sn, StringComparison.OrdinalIgnoreCase);
        }

        // Looks up a property in the device data object (case-insensitive)
        private static JToken FindValueInDeviceData(JObject data, string key)
        {
            if (data == null || string.IsNullOrWhiteSpace(key))
                return null;

            // Try exact match first, then case-insensitive
            var prop = data.Property(key)
                ?? data.Properties().FirstOrDefault(p => string.Equals(p.Name, key, StringComparison.OrdinalIgnoreCase));

            return prop?.Value;
        }

        private static bool TryParseDecimal(JToken token, out decimal value)
        {
            value = 0;
            if (token == null || token.Type == JTokenType.Null)
                return false;

            if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer)
            {
                value = token.Value<decimal>();
                return true;
            }

            return decimal.TryParse(token.ToString(),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out value);
        }
    }
}
