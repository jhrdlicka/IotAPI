using iot.Models;
using iot.Repository;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace iot.Services
{
    public class BragerStatus
    {
        public string BoilerStatus { get; set; }
        public double? BoilerStatusCode { get; set; }
        public double? BoilerTemp { get; set; }
        public double? BoilerSetting { get; set; }
        public double? DhwTemp { get; set; }
        public double? DhwSetting { get; set; }
        public string DhwOperatingMode { get; set; }
        public double? DhwOperatingModeCode { get; set; }
        public double? ReturnTemp { get; set; }
        public double? ReturnSetting { get; set; }
        public double? BurnerPower { get; set; }
        public double? FuelLevel { get; set; }
        public double? Valve1Temp { get; set; }
        public double? Valve1Setting { get; set; }
        public JToken RawParameters { get; set; }

        public DateTime FetchedAt { get; set; }
    }

    public class BragerStatusToSamplesResult
    {
        public bool success { get; set; }
        public int saved { get; set; }
        public int skipped { get; set; }
        public DateTime timestamp { get; set; }
    }

    public class BragerService
    {
        private readonly HttpClient _http;
        private readonly string _baseUrl;
        private readonly string _email;
        private readonly string _password;
        private readonly string _moduleId;
        private readonly string _authPath;
        private readonly string _parametersPath;
        private readonly string _authUrl;
        private readonly string _parametersUrl;
        private readonly Iiot_sampleRepository _iot_sampleRepository;

        private string _accessToken;
        private DateTime _tokenExpiry = DateTime.MinValue;
        private readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

        public BragerService(HttpClient http, IConfiguration configuration, DBContext context, IHubContext<ServerUpdateHub> hubContext)
        {
            _http = http;
            var section = configuration.GetSection("Brager");
            _baseUrl = section["BaseUrl"]?.TrimEnd('/') ?? "https://io.brager.pl";
            _email = section["Email"] ?? "";
            _password = section["Password"] ?? "";
            _moduleId = section["ModuleId"] ?? "WWTHSXYLXF";
            _authPath = section["AuthPath"] ?? "/v1/auth/user";
            _parametersPath = section["ParametersPath"] ?? "/v1/modules/parameters";
            _authUrl = section["AuthUrl"];
            _parametersUrl = section["ParametersUrl"];
            _iot_sampleRepository = new iot_sampleRepository(context, hubContext);
        }

        private async Task EnsureTokenAsync()
        {
            if (!string.IsNullOrEmpty(_accessToken) && DateTime.UtcNow < _tokenExpiry)
                return;

            await _lock.WaitAsync();
            try
            {
                // double-check inside lock
                if (!string.IsNullOrEmpty(_accessToken) && DateTime.UtcNow < _tokenExpiry)
                    return;

                if (string.IsNullOrWhiteSpace(_email) || string.IsNullOrWhiteSpace(_password))
                    throw new InvalidOperationException("Brager credentials are missing in configuration.");

                var body = JsonConvert.SerializeObject(new { email = _email, password = _password });
                var response = await PostWithFallbackOn404Async(
                    new[] { _authUrl, _authPath, "/v1/auth/user", "/v1/user", "/v1/login", "/v1/auth/login" },
                    body,
                    includeAuthHeader: false);

                var json = await EnsureSuccessAndReadBodyAsync(response, "authentication");
                var obj = JObject.Parse(json);

                _accessToken = obj["accessToken"]?.ToString();

                // Parse expiry from JWT or fall back to 6 hours
                if (DateTime.TryParse(obj["expiresAt"]?.ToString(), out var exp))
                    _tokenExpiry = exp.ToUniversalTime().AddMinutes(-5);
                else
                    _tokenExpiry = DateTime.UtcNow.AddHours(6);
            }
            finally
            {
                _lock.Release();
            }
        }

        public async Task<BragerStatus> GetStatusAsync()
        {
            await EnsureTokenAsync();

            var body = JsonConvert.SerializeObject(new { modules = new[] { _moduleId } });
            var response = await PostWithFallbackOn404Async(
                new[] { _parametersUrl, _parametersPath, "/v1/modules/parameters", "/v1/parameters" },
                body,
                includeAuthHeader: true);

            // If unauthorized, force token refresh and retry once
            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _accessToken = null;
                _tokenExpiry = DateTime.MinValue;
                await EnsureTokenAsync();

                response = await PostWithFallbackOn404Async(
                    new[] { _parametersUrl, _parametersPath, "/v1/modules/parameters", "/v1/parameters" },
                    body,
                    includeAuthHeader: true);
            }

            var json = await EnsureSuccessAndReadBodyAsync(response, "status fetch");
            var root = JObject.Parse(json);

            var parametersNode = ResolveParametersNode(root, _moduleId);

            var boilerStatusCodeFromP4 = NormalizeDiscreteCode(GetDoubleAt(parametersNode, "P4", 16, "s", "v"));
            var boilerStatusTextRaw = GetString(parametersNode, "P1") ?? GetString(parametersNode, "P2") ?? GetString(parametersNode, "P3");
            var boilerStatusCodeFromAnyText = FindBoilerStatusCodeInParameters(parametersNode);
            var boilerStatusText = NormalizeBoilerStatusText(boilerStatusTextRaw) ?? MapBoilerStatus(boilerStatusCodeFromAnyText);
            var boilerStatusCodeFromText = ParseBoilerStatusCode(boilerStatusTextRaw) ?? ParseBoilerStatusCode(boilerStatusText);

            var boilerTemp = GetDoubleAt(parametersNode, "P4", 0) ?? GetDouble(parametersNode, "P4");
            var returnTemp = GetDoubleAt(parametersNode, "P4", 1) ?? GetDouble(parametersNode, "P5") ?? boilerTemp;
            var dhwTemp = GetDoubleAt(parametersNode, "P4", 2) ?? GetDouble(parametersNode, "P6");
            var valve1Temp = GetDoubleAt(parametersNode, "P4", 5) ?? GetDoubleAt(parametersNode, "P4", 3);
            var valve1Setting = GetDoubleAt(parametersNode, "P6", 53) ?? GetDoubleAt(parametersNode, "P4", 5);
            var boilerSetting = GetDoubleAt(parametersNode, "P6", 0);
            var returnSetting = GetDoubleAt(parametersNode, "P6", 1);
            var dhwSetting = GetDoubleAt(parametersNode, "P6", 0, "n", "v") ?? GetDoubleAt(parametersNode, "P10", 5, "n", "v") ?? GetDoubleAt(parametersNode, "P6", 51);
            var dhwOperatingModeCode = GetDoubleAt(parametersNode, "P6", 46);
            var burnerPower = GetBurnerPower(parametersNode);
            var fuelLevel = GetDoubleAt(parametersNode, "P4", 8);

            // Prefer telemetry code from P4 first; text is fallback only when telemetry is missing.
            var boilerStatusCode = boilerStatusCodeFromP4 ?? boilerStatusCodeFromText ?? boilerStatusCodeFromAnyText;

            // DasPell payload can keep P4.s16 at 2 for multiple sub-states; P5.s40 + P5.s0 + P4.v13 differentiate phase.
            var boilerPhaseCode = NormalizeDiscreteCode(GetDoubleAt(parametersNode, "P5", 40, "s", "v"));
            var boilerControllerState = GetDoubleAt(parametersNode, "P5", 0, "s", "v");
            var boilerSubstateCode = NormalizeDiscreteCode(GetDoubleAt(parametersNode, "P4", 13, "v"));
            if (boilerStatusCode == 2 && boilerPhaseCode == 3)
                boilerStatusCode = 4; // Cleaning
            else if (boilerStatusCode == 2 && boilerControllerState == 9)
                boilerStatusCode = 3; // Ignition (P5.s0==9 is primary signal, independent of burnerPower)
            else if (boilerStatusCode == 2 && boilerPhaseCode == 1 && boilerControllerState == 1 && boilerSubstateCode == 2 && (!burnerPower.HasValue || burnerPower.Value <= 1.0))
                boilerStatusCode = 0; // Standby
            else if (boilerStatusCode == 2 && burnerPower.HasValue && burnerPower.Value > 1.0 && boilerControllerState != 9)
                boilerStatusCode = 1; // Work

            var boilerStatus = MapBoilerStatus(boilerStatusCode) ?? boilerStatusText;
            boilerStatus = ResolveBoilerStatusByTelemetry(boilerStatus, burnerPower);
            boilerStatusCode = ParseBoilerStatusCode(boilerStatus) ?? boilerStatusCode;
            var dhwOperatingMode = MapDhwOperatingMode(dhwOperatingModeCode) ?? dhwOperatingModeCode?.ToString(System.Globalization.CultureInfo.InvariantCulture);

            return new BragerStatus
            {
                BoilerStatus      = boilerStatus,
                BoilerStatusCode  = boilerStatusCode,
                BoilerTemp        = boilerTemp,
                BoilerSetting     = boilerSetting,
                DhwTemp           = dhwTemp,
                DhwSetting        = dhwSetting,
                DhwOperatingMode  = dhwOperatingMode,
                DhwOperatingModeCode = dhwOperatingModeCode,
                ReturnTemp        = returnTemp,
                ReturnSetting     = returnSetting,
                BurnerPower       = burnerPower,
                FuelLevel         = fuelLevel,
                Valve1Temp        = valve1Temp,
                Valve1Setting     = valve1Setting,
                RawParameters     = parametersNode?.DeepClone(),

                FetchedAt         = DateTime.UtcNow
            };
        }

        public async Task<BragerStatusToSamplesResult> SaveStatusAsSamplesAsync()
        {
            var status = await GetStatusAsync();
            var timestamp = DateTime.UtcNow;

            var values = new Dictionary<string, double?>
            {
                ["BOILERSTATUS"] = status.BoilerStatusCode,
                ["BOILERTEMP"] = status.BoilerTemp,
                ["BOILERSETTING"] = status.BoilerSetting,
                ["DHWTEMP"] = status.DhwTemp,
                ["DHWSETTING"] = status.DhwSetting,
                ["DHWOPERATINGMODE"] = status.DhwOperatingModeCode,
                ["RETURNTEMP"] = status.ReturnTemp,
                ["RETURNSETTING"] = status.ReturnSetting,
                ["BURNERPOWER"] = status.BurnerPower,
                ["FUELLEVEL"] = status.FuelLevel,
                ["VALVE1TEMP"] = status.Valve1Temp,
                ["VALVE1SETTING"] = status.Valve1Setting
            };

            var saved = 0;
            var skipped = 0;

            foreach (var item in values)
            {
                var deviceCode = "BRAGER." + item.Key;

                if (!item.Value.HasValue)
                {
                    skipped++;
                    continue;
                }

                var sample = new iot_sample
                {
                    timestamp = timestamp,
                    value = (decimal)item.Value.Value
                };

                var result = await _iot_sampleRepository.Postiot_sample_devicecode(deviceCode, sample, true);
                if (result?.Value != null)
                    saved++;
                else
                    skipped++;
            }

            return new BragerStatusToSamplesResult
            {
                success = true,
                saved = saved,
                skipped = skipped,
                timestamp = timestamp
            };
        }

        public async Task SetDhwOperatingModeAsync(string mode, int? code = null)
        {
            await EnsureTokenAsync();

            var modeCode = code ?? ParseDhwOperatingMode(mode);
            if (modeCode < 0 || modeCode > 3)
                throw new ArgumentOutOfRangeException(nameof(code), "DHW operating mode must be between 0 and 3.");

            var body = JsonConvert.SerializeObject(new
            {
                devid = _moduleId,
                pool = "P6",
                parameter = "v46",
                value = modeCode,
                parameterName = "parameters.PARAM_46",
                unit = 12
            });

            var response = await PostWithFallbackOn404Async(
                new[] { "/v1/module/command" },
                body,
                includeAuthHeader: true);

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _accessToken = null;
                _tokenExpiry = DateTime.MinValue;
                await EnsureTokenAsync();

                response = await PostWithFallbackOn404Async(
                    new[] { "/v1/module/command" },
                    body,
                    includeAuthHeader: true);
            }

            await EnsureSuccessAndReadBodyAsync(response, "set DHW operating mode");
        }

        private async Task<HttpResponseMessage> PostWithFallbackOn404Async(string[] paths, string body, bool includeAuthHeader)
        {
            HttpResponseMessage response = null;

            foreach (var rawPath in paths)
            {
                if (string.IsNullOrWhiteSpace(rawPath))
                    continue;

                var url = rawPath.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? rawPath
                    : $"{_baseUrl}{(rawPath.StartsWith("/") ? rawPath : "/" + rawPath)}";

                var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = new StringContent(body, Encoding.UTF8, "application/json")
                };

                if (includeAuthHeader && !string.IsNullOrWhiteSpace(_accessToken))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);

                response = await _http.SendAsync(request);
                if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
                    return response;
            }

            return response ?? new HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        }

        private static async Task<string> EnsureSuccessAndReadBodyAsync(HttpResponseMessage response, string operation)
        {
            var body = response == null ? string.Empty : await response.Content.ReadAsStringAsync();
            if (response == null || !response.IsSuccessStatusCode)
            {
                var url = response?.RequestMessage?.RequestUri?.ToString() ?? "(unknown URL)";
                var status = response == null ? "no response" : $"{(int)response.StatusCode} {response.ReasonPhrase}";
                throw new HttpRequestException($"Brager {operation} failed at {url}: {status}. Response: {body}");
            }

            return body;
        }

        private static JToken ResolveParametersNode(JObject root, string moduleId)
        {
            if (root == null) return null;

            var moduleNode = root[moduleId];
            if (moduleNode != null)
                return moduleNode["parameters"] ?? moduleNode["params"] ?? moduleNode;

            var modules = root["modules"] as JArray;
            if (modules != null)
            {
                foreach (var m in modules)
                {
                    var id = m?["module"]?.ToString() ?? m?["moduleId"]?.ToString() ?? m?["id"]?.ToString();
                    if (string.Equals(id, moduleId, StringComparison.OrdinalIgnoreCase))
                        return m["parameters"] ?? m["params"] ?? m;
                }

                var first = modules.Count > 0 ? modules[0] : null;
                if (first != null)
                    return first["parameters"] ?? first["params"] ?? first;
            }

            return root["parameters"] ?? root["params"] ?? root.First?.First ?? root;
        }

        private static JToken ResolveParameterValue(JToken node, string key)
        {
            if (node == null) return null;

            var direct = node[key];
            if (direct != null)
                return direct["value"] ?? direct;

            var array = node as JArray;
            if (array != null)
            {
                foreach (var item in array)
                {
                    var code = item?["code"]?.ToString() ?? item?["name"]?.ToString() ?? item?["symbol"]?.ToString();
                    if (string.Equals(code, key, StringComparison.OrdinalIgnoreCase))
                        return item["value"] ?? item;
                }
            }

            return null;
        }

        private static JToken UnwrapValue(JToken token)
        {
            var current = token;
            while (current is JObject obj)
            {
                if (obj["value"] != null)
                {
                    current = obj["value"];
                    continue;
                }

                var variantValue = GetVariantValue(obj);
                if (variantValue != null)
                {
                    current = variantValue;
                    continue;
                }

                break;
            }

            return current;
        }

        private static double? GetDoubleAt(JToken node, string key, int index, params string[] prefixes)
        {
            var param = node?[key] as JObject;
            if (param == null)
                return null;

            var effectivePrefixes = prefixes != null && prefixes.Length > 0 ? prefixes : new[] { "v" };
            foreach (var prefix in effectivePrefixes)
            {
                var token = param[prefix + index]?["value"];
                if (token == null || token.Type == JTokenType.Null)
                    continue;

                if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer)
                    return token.Value<double>();

                if (double.TryParse(token.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                    return parsed;
            }

            return null;
        }

        private static string MapBoilerStatus(double? code)
        {
            if (!code.HasValue)
                return null;

            switch ((int)code.Value)
            {
                case 0: return "Standby";
                case 1: return "Work";
                case 2: return "Damping";
                case 3: return "Ignition";
                case 4: return "Cleaning";
                default: return null;
            }
        }

        private static string NormalizeBoilerStatusText(string value)
        {
            var code = ParseBoilerStatusCode(value);
            return code.HasValue ? MapBoilerStatus(code) : null;
        }

        private static string ResolveBoilerStatusByTelemetry(string boilerStatus, double? burnerPower)
        {
            if (!burnerPower.HasValue)
                return boilerStatus;

            // Real burner output means active work even if state code lags in telemetry.
            if (burnerPower.Value > 1.0)
            {
                if (string.Equals(boilerStatus, "Standby", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(boilerStatus, "Damping", StringComparison.OrdinalIgnoreCase))
                {
                    return "Work";
                }
            }

            return boilerStatus;
        }

        private static double? FindBoilerStatusCodeInParameters(JToken parametersNode)
        {
            return FindBoilerStatusCodeInToken(parametersNode, 0);
        }

        private static double? FindBoilerStatusCodeInToken(JToken token, int depth)
        {
            if (token == null || depth > 8)
                return null;

            if (token.Type == JTokenType.String)
                return ParseBoilerStatusCode(token.ToString());

            if (token is JObject obj)
            {
                foreach (var property in obj.Properties())
                {
                    var found = FindBoilerStatusCodeInToken(property.Value, depth + 1);
                    if (found.HasValue)
                        return found;
                }
            }
            else if (token is JArray arr)
            {
                foreach (var item in arr)
                {
                    var found = FindBoilerStatusCodeInToken(item, depth + 1);
                    if (found.HasValue)
                        return found;
                }
            }

            return null;
        }

        private static double? ParseBoilerStatusCode(string status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return null;

            var normalized = status.Trim();
            if (double.TryParse(normalized, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var numeric))
                return NormalizeDiscreteCode(numeric);

            var lowered = normalized.ToLowerInvariant();

            if (lowered.Contains("damping") || lowered.Contains("wygasz") || lowered.Contains("dohas"))
                return 2;

            if (lowered.Contains("ignition") || lowered.Contains("zapal") || lowered.Contains("rozpal"))
                return 3;

            if (lowered.Contains("cleaning") || lowered.Contains("czyszc") || lowered.Contains("ÄŤist") || lowered.Contains("cist"))
                return 4;

            if (lowered.Contains("work") || lowered.Contains("praca") || lowered.Contains("provoz"))
                return 1;

            if (lowered.Contains("standby") || lowered.Contains("ready") || lowered.Contains("postoj") || lowered.Contains("pohotovost") || lowered.Contains("czuwanie"))
                return 0;

            switch (lowered)
            {
                case "standby":
                case "ready":
                case "postoj":
                case "pohotovost":
                case "czuwanie":
                    return 0;

                case "work":
                case "praca":
                case "provoz":
                    return 1;

                case "damping":
                case "wygaszanie":
                case "dohasanie":
                case "dohasĂ­nĂˇnĂ­":
                case "dohasinani":
                    return 2;

                case "ignition":
                case "zapalanie":
                case "rozpalanie":
                case "zapalovĂˇnĂ­":
                case "zapalovani":
                    return 3;

                case "cleaning":
                case "czyszczenie":
                case "ÄŤiĹˇtÄ›nĂ­":
                case "cisteni":
                    return 4;

                default:
                    return null;
            }
        }

        private static double? NormalizeDiscreteCode(double? rawCode)
        {
            if (!rawCode.HasValue)
                return null;

            var truncated = Math.Truncate(rawCode.Value);
            return truncated >= 0 && truncated <= 4 ? truncated : (double?)null;
        }

        private static string MapDhwOperatingMode(double? code)
        {
            if (!code.HasValue)
                return null;

            switch ((int)code.Value)
            {
                case 0: return "Off";
                case 1: return "Winter";
                case 2: return "Summer";
                case 3: return "Automatic winter/summer";
                default: return null;
            }
        }

        private static double? GetBurnerPower(JToken parametersNode)
        {
            var burnerPowerTenthsKw = GetDoubleAt(parametersNode, "P4", 14);
            if (burnerPowerTenthsKw.HasValue)
                return burnerPowerTenthsKw.Value / 10.0;

            return GetDouble(parametersNode, "P9") ?? GetDouble(parametersNode, "P8");
        }

        private static int ParseDhwOperatingMode(string mode)
        {
            var value = mode?.Trim();
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException("DHW operating mode is required.", nameof(mode));

            if (int.TryParse(value, out var numeric))
                return numeric;

            switch (value.ToLowerInvariant())
            {
                case "off": return 0;
                case "winter": return 1;
                case "summer": return 2;
                case "automatic winter/summer":
                case "automatic":
                case "auto":
                    return 3;
                default:
                    throw new ArgumentException("Unsupported DHW operating mode. Use Off, Winter, Summer, or Automatic winter/summer.", nameof(mode));
            }
        }

        private static JToken GetVariantValue(JObject obj)
        {
            for (var i = 0; i <= 30; i++)
            {
                var variant = obj["v" + i];
                var value = variant?["value"] ?? variant;
                if (value != null && value.Type != JTokenType.Null)
                    return value;
            }

            foreach (var prop in obj.Properties())
            {
                if (prop.Name.Length > 1 && prop.Name[0] == 'v' && char.IsDigit(prop.Name[1]))
                {
                    var value = prop.Value?["value"] ?? prop.Value;
                    if (value != null && value.Type != JTokenType.Null)
                        return value;
                }
            }

            return null;
        }

        private static double? GetDouble(JToken node, string key)
        {
            var val = UnwrapValue(ResolveParameterValue(node, key));
            if (val == null || val.Type == JTokenType.Null)
                return null;

            if (val.Type == JTokenType.Float || val.Type == JTokenType.Integer)
                return val.Value<double>();

            if (double.TryParse(val.ToString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
                return parsed;

            return null;
        }

        private static string GetString(JToken node, string key)
        {
            var val = UnwrapValue(ResolveParameterValue(node, key));
            return val?.Type == JTokenType.Null ? null : val?.ToString();
        }
    }
}