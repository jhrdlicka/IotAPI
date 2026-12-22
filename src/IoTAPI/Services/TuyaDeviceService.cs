using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json.Linq;

namespace iot.Services
{
    public class TuyaDeviceService
    {
        private readonly TuyaApiClient _apiClient;
        private readonly TuyaTokenService _tokenService;
        private readonly IMemoryCache _cache;
        private readonly TuyaOptions _options;

        public TuyaDeviceService(TuyaApiClient apiClient, TuyaTokenService tokenService, IMemoryCache cache, IConfiguration configuration)
        {
            _apiClient = apiClient;
            _tokenService = tokenService;
            _cache = cache;
            _options = configuration.GetSection("Tuya").Get<TuyaOptions>() ?? new TuyaOptions();
        }

        public async Task<IReadOnlyList<TuyaDeviceItem>> GetDevicesAsync()
        {
            var cacheKey = "tuya:devices";
            if (_cache.TryGetValue(cacheKey, out IReadOnlyList<TuyaDeviceItem> cached) && cached != null)
                return cached;

            var uid = _tokenService.ConfiguredUid;
            if (string.IsNullOrWhiteSpace(uid))
                throw new InvalidOperationException("Tuya Uid is not configured.");

            var result = await _apiClient.GetAsync<List<TuyaDeviceItem>>($"/v1.0/users/{uid}/devices");
            var normalized = (result ?? new List<TuyaDeviceItem>()).Where(x => x != null).ToList();

            _cache.Set(cacheKey, normalized, TimeSpan.FromSeconds(Math.Max(1, _options.DeviceListCacheSeconds)));
            return normalized;
        }

        public async Task<IReadOnlyList<TuyaStatusItem>> GetDeviceStatusAsync(string deviceId)
        {
            ValidateDeviceId(deviceId);
            var result = await _apiClient.GetAsync<List<TuyaStatusItem>>($"/v1.0/iot-03/devices/{deviceId}/status") ?? new List<TuyaStatusItem>();
            NormalizeStatusValues(result);
            return result;
        }

        public async Task<TuyaFunctionsResult> GetDeviceFunctionsAsync(string deviceId)
        {
            ValidateDeviceId(deviceId);
            var cacheKey = "tuya:functions:" + deviceId;
            if (_cache.TryGetValue(cacheKey, out TuyaFunctionsResult cached) && cached != null)
                return cached;

            var result = await _apiClient.GetAsync<TuyaFunctionsResult>($"/v1.0/iot-03/devices/{deviceId}/functions");
            _cache.Set(cacheKey, result, TimeSpan.FromMinutes(Math.Max(1, _options.FunctionsCacheMinutes)));
            return result;
        }

        public async Task<TuyaDeviceSpecificationsResult> GetDeviceSpecificationsAsync(string deviceId)
        {
            ValidateDeviceId(deviceId);
            return await _apiClient.GetAsync<TuyaDeviceSpecificationsResult>($"/v1.0/devices/{deviceId}/specifications");
        }

        public async Task<TuyaDeviceLogsResult> GetDeviceLogsAsync(string deviceId)
        {
            ValidateDeviceId(deviceId);
            return await _apiClient.GetAsync<TuyaDeviceLogsResult>($"/v1.0/iot-03/devices/{deviceId}/logs");
        }

        public async Task<TuyaStatisticsResponse> GetStatisticsTypesAsync(string deviceId, string code)
        {
            ValidateDeviceId(deviceId);
            var normalizedCode = NormalizeCode(code);
            await EnsureStatisticsDiagnosticsAsync(deviceId, normalizedCode, null, null);
            var path = BuildStatisticsPath(deviceId, "all-statistic-type", normalizedCode, null, null);
            return await FetchStatisticsAsync(deviceId, normalizedCode, path);
        }

        public async Task<TuyaStatisticsResponse> GetStatisticsTotalAsync(string deviceId, string code)
        {
            ValidateDeviceId(deviceId);
            var normalizedCode = NormalizeCode(code);
            await EnsureStatisticsDiagnosticsAsync(deviceId, normalizedCode, null, null);
            var path = BuildStatisticsPath(deviceId, "statistics/total", normalizedCode, null, null);
            return await FetchStatisticsAsync(deviceId, normalizedCode, path);
        }

        public async Task<TuyaStatisticsResponse> GetStatisticsSeriesAsync(string deviceId, string interval, string startTime, string endTime, string code)
        {
            ValidateDeviceId(deviceId);
            var normalizedCode = NormalizeCode(code);
            ValidateTimeRange(startTime, endTime);

            if (!IsSupportedInterval(interval))
                throw new ArgumentException("Supported intervals are quarters, hours, days, weeks, and months.", nameof(interval));

            await EnsureStatisticsDiagnosticsAsync(deviceId, normalizedCode, startTime, endTime);
            var path = BuildStatisticsPath(deviceId, "statistics/" + interval, normalizedCode, startTime, endTime);
            return await FetchStatisticsAsync(deviceId, normalizedCode, path);
        }

        public async Task<TuyaStatisticsDiagnosticsResponse> GetStatisticsDiagnosticsAsync(string deviceId, string startTime, string endTime, string code)
        {
            ValidateDeviceId(deviceId);
            var normalizedCode = NormalizeCode(code);
            ValidateTimeRange(startTime, endTime);

            var diagnostics = await BuildStatisticsDiagnosticsAsync(deviceId, normalizedCode, startTime, endTime);
            return new TuyaStatisticsDiagnosticsResponse
            {
                Success = diagnostics.StatisticsAvailable,
                DeviceId = deviceId,
                Code = normalizedCode,
                Diagnostics = diagnostics,
                Error = diagnostics.StatisticsAvailable
                    ? null
                    : new TuyaStatisticsError
                    {
                        Code = diagnostics.StatisticsApiSubscribed ? "STATISTICS_NOT_AVAILABLE" : "STATISTICS_API_NOT_SUBSCRIBED",
                        Message = diagnostics.StatisticsApiSubscribed
                            ? "Energy statistics are not available for this device."
                            : "Tuya statistics API is not subscribed for this cloud project.",
                        TuyaCode = diagnostics.FailedTuyaCode,
                        TuyaMessage = diagnostics.FailedTuyaMessage
                    }
            };
        }

        public async Task<bool> SendCommandsAsync(string deviceId, TuyaCommandsRequest request)
        {
            ValidateDeviceId(deviceId);
            if (request?.Commands == null || request.Commands.Count == 0)
                throw new ArgumentException("At least one command is required.", nameof(request));

            foreach (var command in request.Commands)
            {
                if (command == null || string.IsNullOrWhiteSpace(command.Code))
                    throw new ArgumentException("Each command must contain a non-empty code.", nameof(request));
            }

            var result = await _apiClient.PostAsync<bool>($"/v1.0/iot-03/devices/{deviceId}/commands", request);
            return result;
        }

        private async Task EnsureStatisticsDiagnosticsAsync(string deviceId, string code, string startTime, string endTime)
        {
            var cacheKey = BuildDiagnosticsCacheKey(deviceId, code, startTime, endTime);
            if (_cache.TryGetValue(cacheKey, out TuyaStatisticsDiagnostics _))
                return;

            var diagnostics = await BuildStatisticsDiagnosticsAsync(deviceId, code, startTime, endTime);
            _cache.Set(cacheKey, diagnostics, TimeSpan.FromMinutes(5));
        }

        private async Task<TuyaStatisticsDiagnostics> BuildStatisticsDiagnosticsAsync(string deviceId, string code, string startTime, string endTime)
        {
            var diagnostics = new TuyaStatisticsDiagnostics
            {
                DeviceId = deviceId,
                Code = code,
                CheckedAtUtc = DateTime.UtcNow,
                Findings = new List<TuyaStatisticsDiagnosticItem>()
            };

            var statusProbe = await ProbeAsync($"/v1.0/iot-03/devices/{deviceId}/status");
            diagnostics.DeviceAvailable = statusProbe.Success;
            diagnostics.Findings.Add(statusProbe.ToItem("device_status"));

            var typesProbe = await ProbeAsync(BuildStatisticsPath(deviceId, "all-statistic-type", code, null, null));
            diagnostics.StatisticsApiSubscribed = typesProbe.Success || !IsNoPermission(typesProbe.TuyaCode);
            diagnostics.Findings.Add(typesProbe.ToItem("statistics_types"));

            var dpSupported = false;
            if (typesProbe.Success && typesProbe.Result != null)
            {
                var token = typesProbe.Result;
                if (token.Type == JTokenType.Array)
                {
                    foreach (var entry in token)
                    {
                        var codeToken = entry?["code"] ?? entry?["dp_code"];
                        if (string.Equals(codeToken?.ToString(), code, StringComparison.OrdinalIgnoreCase))
                        {
                            dpSupported = true;
                            break;
                        }
                    }
                }
                else
                {
                    dpSupported = true;
                }
            }

            diagnostics.DpCodeSupported = dpSupported || !typesProbe.Success;

            var totalProbe = await ProbeAsync(BuildStatisticsPath(deviceId, "statistics/total", code, null, null));
            diagnostics.Findings.Add(totalProbe.ToItem("statistics_total"));

            var daysProbe = await ProbeAsync(BuildStatisticsPath(deviceId, "statistics/days", code, startTime, endTime));
            diagnostics.TimeStatisticsAvailable = daysProbe.Success;
            diagnostics.Findings.Add(daysProbe.ToItem("statistics_days"));

            diagnostics.StatisticsAvailable = totalProbe.Success || daysProbe.Success || typesProbe.Success;
            diagnostics.FailedTuyaCode = FirstFailureCode(statusProbe, typesProbe, totalProbe, daysProbe);
            diagnostics.FailedTuyaMessage = FirstFailureMessage(statusProbe, typesProbe, totalProbe, daysProbe);
            return diagnostics;
        }

        private async Task<TuyaStatisticsResponse> FetchStatisticsAsync(string deviceId, string code, string path)
        {
            try
            {
                var result = await _apiClient.GetAsync<JToken>(path);
                return new TuyaStatisticsResponse
                {
                    Success = true,
                    DeviceId = deviceId,
                    Code = code,
                    Unit = TryExtractUnit(result),
                    Data = result
                };
            }
            catch (TuyaApiException ex)
            {
                return CreateFailedStatisticsResponse(deviceId, code, ex.Code, ex.Message);
            }
        }

        private async Task<TuyaStatisticsProbeResult> ProbeAsync(string path)
        {
            try
            {
                var result = await _apiClient.GetAsync<JToken>(path);
                return new TuyaStatisticsProbeResult
                {
                    Success = true,
                    Path = path,
                    Result = result
                };
            }
            catch (TuyaApiException ex)
            {
                return new TuyaStatisticsProbeResult
                {
                    Success = false,
                    Path = path,
                    TuyaCode = ex.Code,
                    TuyaMessage = ex.Message
                };
            }
            catch (Exception ex)
            {
                return new TuyaStatisticsProbeResult
                {
                    Success = false,
                    Path = path,
                    TuyaCode = "UPSTREAM_ERROR",
                    TuyaMessage = ex.Message
                };
            }
        }

        private static TuyaStatisticsResponse CreateFailedStatisticsResponse(string deviceId, string code, string tuyaCode, string tuyaMessage)
        {
            var mappedCode = "STATISTICS_NOT_AVAILABLE";
            var mappedMessage = "Energy statistics are not available for this device.";

            if (IsNoPermission(tuyaCode))
            {
                mappedCode = "STATISTICS_API_NOT_SUBSCRIBED";
                mappedMessage = "Tuya statistics API is not subscribed for this cloud project.";
            }
            else if (string.Equals(tuyaCode, "1108", StringComparison.OrdinalIgnoreCase))
            {
                mappedCode = "INVALID_UPSTREAM_PATH";
                mappedMessage = "Tuya API path is invalid for this project or region.";
            }
            else if (string.Equals(tuyaCode, "1010", StringComparison.OrdinalIgnoreCase))
            {
                mappedCode = "AUTHENTICATION_ERROR";
                mappedMessage = "Tuya authentication failed or token expired.";
            }
            else if (string.Equals(tuyaCode, "429", StringComparison.OrdinalIgnoreCase))
            {
                mappedCode = "RATE_LIMIT_EXCEEDED";
                mappedMessage = "Tuya request rate limit was exceeded.";
            }

            return new TuyaStatisticsResponse
            {
                Success = false,
                DeviceId = deviceId,
                Code = code,
                Error = new TuyaStatisticsError
                {
                    Code = mappedCode,
                    Message = mappedMessage,
                    TuyaCode = tuyaCode,
                    TuyaMessage = tuyaMessage
                }
            };
        }

        private static string BuildStatisticsPath(string deviceId, string suffix, string code, string startTime, string endTime)
        {
            var queryItems = new List<string>
            {
                "code=" + Uri.EscapeDataString(code)
            };

            if (!string.IsNullOrWhiteSpace(startTime))
                queryItems.Add("start_time=" + Uri.EscapeDataString(startTime));

            if (!string.IsNullOrWhiteSpace(endTime))
                queryItems.Add("end_time=" + Uri.EscapeDataString(endTime));

            return $"/v1.0/devices/{deviceId}/{suffix}?{string.Join("&", queryItems)}";
        }

        private static bool IsSupportedInterval(string interval)
        {
            return string.Equals(interval, "quarters", StringComparison.OrdinalIgnoreCase)
                || string.Equals(interval, "hours", StringComparison.OrdinalIgnoreCase)
                || string.Equals(interval, "days", StringComparison.OrdinalIgnoreCase)
                || string.Equals(interval, "weeks", StringComparison.OrdinalIgnoreCase)
                || string.Equals(interval, "months", StringComparison.OrdinalIgnoreCase);
        }

        private static string NormalizeCode(string code)
        {
            return string.IsNullOrWhiteSpace(code) ? "add_ele" : code.Trim();
        }

        private static void ValidateTimeRange(string startTime, string endTime)
        {
            var hasStart = !string.IsNullOrWhiteSpace(startTime);
            var hasEnd = !string.IsNullOrWhiteSpace(endTime);

            if (hasStart != hasEnd)
                throw new ArgumentException("start_time and end_time must be provided together.");
        }

        private static string TryExtractUnit(JToken result)
        {
            var unit = result?["unit"]?.ToString();
            if (!string.IsNullOrWhiteSpace(unit))
                return unit;

            if (result is JArray array && array.Count > 0)
                return array[0]?["unit"]?.ToString();

            return null;
        }

        private static string BuildDiagnosticsCacheKey(string deviceId, string code, string startTime, string endTime)
        {
            return "tuya:stats:diag:" + deviceId + ":" + code + ":" + (startTime ?? string.Empty) + ":" + (endTime ?? string.Empty);
        }

        private static string FirstFailureCode(params TuyaStatisticsProbeResult[] probes)
        {
            foreach (var probe in probes)
            {
                if (!probe.Success && !string.IsNullOrWhiteSpace(probe.TuyaCode))
                    return probe.TuyaCode;
            }

            return null;
        }

        private static string FirstFailureMessage(params TuyaStatisticsProbeResult[] probes)
        {
            foreach (var probe in probes)
            {
                if (!probe.Success && !string.IsNullOrWhiteSpace(probe.TuyaMessage))
                    return probe.TuyaMessage;
            }

            return null;
        }

        private static bool IsNoPermission(string tuyaCode)
        {
            return string.Equals(tuyaCode, "28841101", StringComparison.OrdinalIgnoreCase)
                || string.Equals(tuyaCode, "28841105", StringComparison.OrdinalIgnoreCase);
        }

        private static void NormalizeStatusValues(List<TuyaStatusItem> statusItems)
        {
            if (statusItems == null)
                return;

            foreach (var item in statusItems)
            {
                if (item == null || !string.Equals(item.Code, "cur_power", StringComparison.OrdinalIgnoreCase))
                    continue;

                var raw = item.Value?.ToString();
                if (!decimal.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsed))
                    continue;

                item.Value = JToken.FromObject(parsed / 10m);
            }
        }

        private static void ValidateDeviceId(string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId))
                throw new ArgumentException("deviceId is required.", nameof(deviceId));
        }

        private class TuyaStatisticsProbeResult
        {
            public bool Success { get; set; }
            public string Path { get; set; }
            public string TuyaCode { get; set; }
            public string TuyaMessage { get; set; }
            public JToken Result { get; set; }

            public TuyaStatisticsDiagnosticItem ToItem(string step)
            {
                return new TuyaStatisticsDiagnosticItem
                {
                    Step = step,
                    Success = Success,
                    Endpoint = Path,
                    TuyaCode = TuyaCode,
                    TuyaMessage = TuyaMessage
                };
            }
        }
    }
}

