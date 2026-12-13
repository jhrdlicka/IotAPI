using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace currentweather.Services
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
