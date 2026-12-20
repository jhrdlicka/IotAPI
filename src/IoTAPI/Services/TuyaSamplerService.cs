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

namespace iot.Services
{
    public class TuyaSamplerResult
    {
        public bool success { get; set; }
        public int saved { get; set; }
        public int skipped { get; set; }
        public int errors { get; set; }
        public DateTime timestamp { get; set; }
        public int masterDevicesFound { get; set; }
        public int tuyaDevicesFound { get; set; }
        public int sampleDevicesFound { get; set; }
        public List<string> messages { get; set; } = new List<string>();
    }

    public class TuyaSamplerService
    {
        private readonly TuyaDeviceService _tuya;
        private readonly DBContext _db;
        private readonly IHubContext<ServerUpdateHub> _hub;

        public TuyaSamplerService(TuyaDeviceService tuya, DBContext db, IHubContext<ServerUpdateHub> hub)
        {
            _tuya = tuya;
            _db = db;
            _hub = hub;
        }

        public async Task<TuyaSamplerResult> SaveSamplesAsync()
        {
            var result = new TuyaSamplerResult
            {
                timestamp = DateTime.UtcNow
            };

            var sampleRepo = new iot_sampleRepository(_db, _hub);

            // 1. Find all TUYA master devices
            var masterDevices = await _db.iot_device
                .Where(d => d.code == "TUYA")
                .ToListAsync();

            if (!masterDevices.Any())
            {
                result.success = true;
                return result;
            }

            result.masterDevicesFound = masterDevices.Count;

            foreach (var master in masterDevices)
            {
                // 2. Find sub-devices with code TUYA.<deviceId>
                var deviceChildren = await _db.iot_device
                    .Where(d => d.masterdeviceid == master.id)
                    .ToListAsync();

                var tuyaDevices = deviceChildren
                    .Select(d => new { device = d, parts = ParseDeviceCode(d.code) })
                    .Where(x => x.parts != null && x.parts.Length == 2)
                    .ToList();

                result.tuyaDevicesFound += tuyaDevices.Count;

                foreach (var td in tuyaDevices)
                {
                    var deviceId = td.parts[1];

                    // 3. Call Tuya status for this device
                    IReadOnlyList<TuyaStatusItem> statusItems;
                    try
                    {
                        statusItems = await _tuya.GetDeviceStatusAsync(deviceId);
                    }
                    catch (Exception ex)
                    {
                        result.errors++;
                        result.messages.Add($"Error fetching status for {td.device.code}: {ex.Message}");
                        continue;
                    }

                    // 4. Find sample sub-devices: TUYA.<deviceId>.<resultKey>
                    var sampleDevices = await _db.iot_device
                        .Where(d => d.masterdeviceid == td.device.id)
                        .ToListAsync();

                    var sampleDefs = sampleDevices
                        .Select(d => new { device = d, parts = ParseDeviceCode(d.code) })
                        .Where(x => x.parts != null && x.parts.Length == 3
                            && x.parts[1] == deviceId)
                        .ToList();

                    result.sampleDevicesFound += sampleDefs.Count;

                    // 5. For each sample device, find matching status item and save
                    foreach (var def in sampleDefs)
                    {
                        var resultKey = def.parts[2];

                        var statusItem = statusItems.FirstOrDefault(s =>
                            string.Equals(s.Code, resultKey, StringComparison.OrdinalIgnoreCase));

                        if (statusItem == null)
                        {
                            result.skipped++;
                            continue;
                        }

                        if (!TryParseDecimal(statusItem.Value?.ToString(), out var decimalValue))
                        {
                            result.skipped++;
                            continue;
                        }

                        decimalValue = ApplyScaleFactor(resultKey, decimalValue);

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

        // Parses "TUYA.bf2c5780d859ed3fd4yatk" → ["TUYA","bf2c5780d859ed3fd4yatk"]
        // Parses "TUYA.bf2c5780d859ed3fd4yatk.co2_value" → ["TUYA","bf2c5780d859ed3fd4yatk","co2_value"]
        private static string[] ParseDeviceCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return null;

            var parts = code.Split('.');
            if (parts.Length < 2 || parts[0] != "TUYA")
                return null;

            return parts;
        }

        private static bool TryParseDecimal(string raw, out decimal value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(raw))
                return false;

            // Handle booleans
            if (raw.Equals("true", StringComparison.OrdinalIgnoreCase)) { value = 1; return true; }
            if (raw.Equals("false", StringComparison.OrdinalIgnoreCase)) { value = 0; return true; }

            return decimal.TryParse(raw,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture,
                out value);
        }

        // Some Tuya codes return raw integer values that need scaling (e.g. va_temperature = tenths of °C)
        private static readonly Dictionary<string, decimal> ScaleFactors = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
        {
            ["va_temperature"] = 0.1m,
        };

        private static decimal ApplyScaleFactor(string code, decimal value)
        {
            return ScaleFactors.TryGetValue(code, out var factor) ? value * factor : value;
        }
    }
}
