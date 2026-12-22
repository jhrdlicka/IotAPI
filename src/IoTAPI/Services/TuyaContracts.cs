using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace iot.Services
{
    public class TuyaOptions
    {
        public string BaseUrl { get; set; } = "https://openapi.tuyaeu.com";
        public string AccessId { get; set; }
        public string AccessSecret { get; set; }
        public string Uid { get; set; }
        public int DeviceListCacheSeconds { get; set; } = 60;
        public int FunctionsCacheMinutes { get; set; } = 30;
        public int TimeoutSeconds { get; set; } = 30;
    }

    public class TuyaTokenState
    {
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }
        public DateTime ExpiresAtUtc { get; set; }
    }

    public class TuyaApiEnvelope<T>
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("t")]
        public long? Timestamp { get; set; }

        [JsonProperty("result")]
        public T Result { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("msg")]
        public string Message { get; set; }
    }

    public class TuyaTokenResult
    {
        [JsonProperty("access_token")]
        public string AccessToken { get; set; }

        [JsonProperty("refresh_token")]
        public string RefreshToken { get; set; }

        [JsonProperty("expire_time")]
        public long ExpireTimeSeconds { get; set; }

        [JsonProperty("uid")]
        public string Uid { get; set; }
    }

    public class TuyaDeviceItem
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("category")]
        public string Category { get; set; }

        [JsonProperty("product_name")]
        public string ProductName { get; set; }

        [JsonProperty("online")]
        public bool? Online { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> Extra { get; set; }
    }

    public class TuyaStatusItem
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("value")]
        public JToken Value { get; set; }
    }

    public class TuyaFunctionItem
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("values")]
        public string ValuesRaw { get; set; }

        public JToken ValuesParsed
        {
            get
            {
                if (string.IsNullOrWhiteSpace(ValuesRaw))
                    return null;

                try
                {
                    return JToken.Parse(ValuesRaw);
                }
                catch
                {
                    return null;
                }
            }
        }
    }

    public class TuyaFunctionsResult
    {
        [JsonProperty("category")]
        public string Category { get; set; }

        [JsonProperty("functions")]
        public List<TuyaFunctionItem> Functions { get; set; }
    }

    public class TuyaDeviceSpecificationsResult
    {
        [JsonProperty("category")]
        public string Category { get; set; }

        [JsonProperty("functions")]
        public List<TuyaFunctionItem> Functions { get; set; }

        [JsonProperty("status")]
        public List<TuyaStatusItem> Status { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> Extra { get; set; }
    }

    public class TuyaDeviceLogsResult
    {
        [JsonProperty("has_next")]
        public bool? HasNext { get; set; }

        [JsonProperty("next_row_key")]
        public string NextRowKey { get; set; }

        [JsonProperty("logs")]
        public List<JToken> Logs { get; set; }

        [JsonExtensionData]
        public IDictionary<string, JToken> Extra { get; set; }
    }

    public class TuyaCommandItem
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("value")]
        public JToken Value { get; set; }
    }

    public class TuyaCommandsRequest
    {
        [JsonProperty("commands")]
        public List<TuyaCommandItem> Commands { get; set; }
    }

    public class TuyaStatisticsResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("device_id")]
        public string DeviceId { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("unit")]
        public string Unit { get; set; }

        [JsonProperty("data")]
        public JToken Data { get; set; }

        [JsonProperty("error")]
        public TuyaStatisticsError Error { get; set; }
    }

    public class TuyaStatisticsDiagnosticsResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("device_id")]
        public string DeviceId { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("diagnostics")]
        public TuyaStatisticsDiagnostics Diagnostics { get; set; }

        [JsonProperty("error")]
        public TuyaStatisticsError Error { get; set; }
    }

    public class TuyaStatisticsError
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }

        [JsonProperty("tuya_code")]
        public string TuyaCode { get; set; }

        [JsonProperty("tuya_message")]
        public string TuyaMessage { get; set; }
    }

    public class TuyaStatisticsDiagnostics
    {
        [JsonProperty("device_id")]
        public string DeviceId { get; set; }

        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("checked_at_utc")]
        public DateTime CheckedAtUtc { get; set; }

        [JsonProperty("device_available")]
        public bool DeviceAvailable { get; set; }

        [JsonProperty("statistics_api_subscribed")]
        public bool StatisticsApiSubscribed { get; set; }

        [JsonProperty("dp_code_supported")]
        public bool DpCodeSupported { get; set; }

        [JsonProperty("statistics_available")]
        public bool StatisticsAvailable { get; set; }

        [JsonProperty("time_statistics_available")]
        public bool TimeStatisticsAvailable { get; set; }

        [JsonProperty("failed_tuya_code")]
        public string FailedTuyaCode { get; set; }

        [JsonProperty("failed_tuya_message")]
        public string FailedTuyaMessage { get; set; }

        [JsonProperty("findings")]
        public List<TuyaStatisticsDiagnosticItem> Findings { get; set; }
    }

    public class TuyaStatisticsDiagnosticItem
    {
        [JsonProperty("step")]
        public string Step { get; set; }

        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("endpoint")]
        public string Endpoint { get; set; }

        [JsonProperty("tuya_code")]
        public string TuyaCode { get; set; }

        [JsonProperty("tuya_message")]
        public string TuyaMessage { get; set; }
    }

    public class ApiSuccessResponse<T>
    {
        [JsonProperty("success")]
        public bool Success { get; set; } = true;

        [JsonProperty("data")]
        public T Data { get; set; }
    }

    public class ApiErrorResponse
    {
        [JsonProperty("success")]
        public bool Success { get; set; } = false;

        [JsonProperty("error")]
        public ApiErrorDetail Error { get; set; }
    }

    public class ApiErrorDetail
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }
    }

    public class TuyaApiException : Exception
    {
        public TuyaApiException(string code, string message) : base(message)
        {
            Code = code;
        }

        public string Code { get; }
    }
}

