using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace iot.Services
{
    public class SolaxService
    {
        private static readonly HashSet<int> AllowedBusinessTypes = new HashSet<int> { 1, 4 };
        private static readonly HashSet<int> AllowedDeviceTypes = new HashSet<int> { 1, 2, 3, 4, 100 };
        private static readonly HashSet<int> AllowedIntervals = new HashSet<int> { 5, 10, 15, 30, 60 };

        private readonly IHttpClientFactory _httpClientFactory;
        private readonly SolaxOptions _options;
        private readonly SemaphoreSlim _tokenLock = new SemaphoreSlim(1, 1);

        private string _accessToken;
        private DateTime _accessTokenExpiresUtc = DateTime.MinValue;

        public SolaxService(IHttpClientFactory httpClientFactory, IConfiguration configuration)
        {
            _httpClientFactory = httpClientFactory;
            _options = configuration.GetSection("SolaX").Get<SolaxOptions>() ?? new SolaxOptions();
        }

        public async Task<JObject> GetPlantsAsync(int businessType, long? plantId, string plantName, int? pageNo)
        {
            ValidateBusinessType(businessType);
            ValidatePositivePage(pageNo);

            var query = new Dictionary<string, string>
            {
                ["businessType"] = businessType.ToString(CultureInfo.InvariantCulture)
            };

            if (plantId.HasValue)
                query["plantId"] = plantId.Value.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(plantName))
                query["plantName"] = plantName.Trim();
            if (pageNo.HasValue)
                query["pageNo"] = pageNo.Value.ToString(CultureInfo.InvariantCulture);

            return await SendBusinessRequestAsync(HttpMethod.Get, "/openapi/v2/plant/page_plant_info", query, null);
        }

        public async Task<JObject> GetDevicesAsync(int businessType, int deviceType, long? plantId, string deviceSn, int? pageNo)
        {
            ValidateBusinessType(businessType);
            ValidateDeviceType(deviceType);
            ValidatePositivePage(pageNo);

            var query = new Dictionary<string, string>
            {
                ["businessType"] = businessType.ToString(CultureInfo.InvariantCulture),
                ["deviceType"] = deviceType.ToString(CultureInfo.InvariantCulture)
            };

            if (plantId.HasValue)
                query["plantId"] = plantId.Value.ToString(CultureInfo.InvariantCulture);
            if (!string.IsNullOrWhiteSpace(deviceSn))
                query["deviceSn"] = deviceSn.Trim();
            if (pageNo.HasValue)
                query["pageNo"] = pageNo.Value.ToString(CultureInfo.InvariantCulture);

            return await SendBusinessRequestAsync(HttpMethod.Get, "/openapi/v2/device/page_device_info", query, null);
        }

        public async Task<JObject> GetPlantRealtimeAsync(long plantId, int businessType)
        {
            if (plantId <= 0)
                throw new ArgumentException("plantId must be greater than 0.", nameof(plantId));
            ValidateBusinessType(businessType);

            var query = new Dictionary<string, string>
            {
                ["plantId"] = plantId.ToString(CultureInfo.InvariantCulture),
                ["businessType"] = businessType.ToString(CultureInfo.InvariantCulture)
            };

            return await SendBusinessRequestAsync(HttpMethod.Get, "/openapi/v2/plant/realtime_data", query, null);
        }

        public async Task<JObject> GetPlantStatisticsAsync(long plantId, int businessType, int dateType, string date)
        {
            if (plantId <= 0)
                throw new ArgumentException("plantId must be greater than 0.", nameof(plantId));
            ValidateBusinessType(businessType);
            ValidateDateTypeAndDate(dateType, date);

            var body = new
            {
                plantId = plantId.ToString(CultureInfo.InvariantCulture),
                businessType,
                dateType,
                date = date.Trim()
            };

            return await SendBusinessRequestAsync(HttpMethod.Post, "/openapi/v2/plant/energy/get_stat_data", null, body);
        }

        public async Task<JObject> GetDeviceRealtimeAsync(string snList, int deviceType, int businessType, int? requestSnType)
        {
            ValidateBusinessType(businessType);
            ValidateDeviceType(deviceType);
            var normalizedSnList = ValidateAndNormalizeSnList(snList);
            ValidateRequestSnType(deviceType, requestSnType);

            var query = new Dictionary<string, string>
            {
                ["snList"] = normalizedSnList,
                ["deviceType"] = deviceType.ToString(CultureInfo.InvariantCulture),
                ["businessType"] = businessType.ToString(CultureInfo.InvariantCulture)
            };

            if (requestSnType.HasValue)
                query["requestSnType"] = requestSnType.Value.ToString(CultureInfo.InvariantCulture);

            return await SendBusinessRequestAsync(HttpMethod.Get, "/openapi/v2/device/realtime_data", query, null);
        }

        public async Task<JObject> GetDeviceHistoryAsync(string snList, int deviceType, int businessType, long startTime, long endTime, int timeInterval, int? requestSnType)
        {
            ValidateBusinessType(businessType);
            ValidateDeviceType(deviceType);
            var normalizedSnList = ValidateAndNormalizeSnList(snList);
            ValidateRequestSnType(deviceType, requestSnType);
            ValidateHistoryRange(startTime, endTime, timeInterval);

            var query = new Dictionary<string, string>
            {
                ["snList"] = normalizedSnList,
                ["deviceType"] = deviceType.ToString(CultureInfo.InvariantCulture),
                ["businessType"] = businessType.ToString(CultureInfo.InvariantCulture),
                ["startTime"] = startTime.ToString(CultureInfo.InvariantCulture),
                ["endTime"] = endTime.ToString(CultureInfo.InvariantCulture),
                ["timeInterval"] = timeInterval.ToString(CultureInfo.InvariantCulture)
            };

            if (requestSnType.HasValue)
                query["requestSnType"] = requestSnType.Value.ToString(CultureInfo.InvariantCulture);

            return await SendBusinessRequestAsync(HttpMethod.Get, "/openapi/v2/device/history_data", query, null);
        }

        private async Task<JObject> SendBusinessRequestAsync(HttpMethod method, string path, IDictionary<string, string> query, object body)
        {
            var requestUri = BuildUri(path, query);
            var response = await SendAuthorizedAsync(method, requestUri, body, retryOnAuthError: true);
            var content = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new SolaxApiException("SOLAX_UPSTREAM_ERROR", $"SolaX API call failed: {(int)response.StatusCode} {response.ReasonPhrase}", (int)HttpStatusCode.BadGateway, content);

            JObject payload;
            try
            {
                payload = JObject.Parse(content);
            }
            catch (Exception ex)
            {
                throw new SolaxApiException("SOLAX_INVALID_JSON", "SolaX API returned invalid JSON.", (int)HttpStatusCode.BadGateway, ex.Message);
            }

            var code = payload["code"]?.Value<int?>();
            if (code != 10000)
            {
                var message = payload["message"]?.ToString() ?? payload["msg"]?.ToString() ?? "SolaX API returned business error.";
                throw new SolaxApiException("SOLAX_UPSTREAM_ERROR", message, (int)HttpStatusCode.BadGateway, payload);
            }

            return payload;
        }

        private async Task<HttpResponseMessage> SendAuthorizedAsync(HttpMethod method, string requestUri, object body, bool retryOnAuthError)
        {
            var token = await GetAccessTokenAsync(forceRefresh: false);
            var response = await SendCoreAsync(method, requestUri, body, token);

            if (retryOnAuthError && (response.StatusCode == HttpStatusCode.Unauthorized || response.StatusCode == HttpStatusCode.Forbidden))
            {
                response.Dispose();
                token = await GetAccessTokenAsync(forceRefresh: true);
                return await SendCoreAsync(method, requestUri, body, token);
            }

            return response;
        }

        private async Task<HttpResponseMessage> SendCoreAsync(HttpMethod method, string requestUri, object body, string token)
        {
            var client = CreateHttpClient();
            var request = new HttpRequestMessage(method, requestUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("bearer", token);

            if (method != HttpMethod.Get && body != null)
            {
                var json = JsonConvert.SerializeObject(body);
                request.Content = new StringContent(json, Encoding.UTF8, "application/json");
            }

            try
            {
                return await client.SendAsync(request);
            }
            catch (TaskCanceledException ex)
            {
                throw new SolaxApiException("SOLAX_TIMEOUT", "SolaX API request timed out.", (int)HttpStatusCode.GatewayTimeout, ex.Message);
            }
            catch (HttpRequestException ex)
            {
                throw new SolaxApiException("SOLAX_NETWORK_ERROR", "SolaX API request failed due to network error.", (int)HttpStatusCode.BadGateway, ex.Message);
            }
        }

        private async Task<string> GetAccessTokenAsync(bool forceRefresh)
        {
            if (!forceRefresh && IsTokenValid())
                return _accessToken;

            await _tokenLock.WaitAsync();
            try
            {
                if (!forceRefresh && IsTokenValid())
                    return _accessToken;

                ValidateSolaxCredentials();

                var client = CreateHttpClient();
                var tokenEndpoint = BuildUri("/openapi/auth/oauth/token", null);
                var form = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("client_id", _options.ClientId),
                    new KeyValuePair<string, string>("client_secret", _options.ClientSecret),
                    new KeyValuePair<string, string>("grant_type", "client_credentials")
                });

                HttpResponseMessage response;
                try
                {
                    response = await client.PostAsync(tokenEndpoint, form);
                }
                catch (TaskCanceledException ex)
                {
                    throw new SolaxApiException("SOLAX_TOKEN_TIMEOUT", "SolaX token request timed out.", (int)HttpStatusCode.GatewayTimeout, ex.Message);
                }
                catch (HttpRequestException ex)
                {
                    throw new SolaxApiException("SOLAX_TOKEN_NETWORK_ERROR", "SolaX token request failed due to network error.", (int)HttpStatusCode.BadGateway, ex.Message);
                }

                var content = await response.Content.ReadAsStringAsync();
                if (!response.IsSuccessStatusCode)
                    throw new SolaxApiException("SOLAX_TOKEN_HTTP_ERROR", "SolaX token request returned HTTP error.", (int)HttpStatusCode.BadGateway, content);

                JObject payload;
                try
                {
                    payload = JObject.Parse(content);
                }
                catch (Exception ex)
                {
                    throw new SolaxApiException("SOLAX_TOKEN_INVALID_JSON", "SolaX token response returned invalid JSON.", (int)HttpStatusCode.BadGateway, ex.Message);
                }

                var code = payload["code"]?.Value<int?>();
                if (code != 0)
                {
                    var message = payload["message"]?.ToString() ?? payload["msg"]?.ToString() ?? "SolaX token endpoint returned business error.";
                    throw new SolaxApiException("SOLAX_TOKEN_ERROR", message, (int)HttpStatusCode.BadGateway, payload);
                }

                var accessToken = payload["result"]?["access_token"]?.ToString();
                var expiresIn = payload["result"]?["expires_in"]?.Value<int?>() ?? 0;
                if (string.IsNullOrWhiteSpace(accessToken) || expiresIn <= 0)
                    throw new SolaxApiException("SOLAX_TOKEN_INVALID", "SolaX token response did not contain valid token data.", (int)HttpStatusCode.BadGateway, payload);

                _accessToken = accessToken;
                _accessTokenExpiresUtc = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 300));
                return _accessToken;
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        private HttpClient CreateHttpClient()
        {
            var client = _httpClientFactory.CreateClient("SolaxHttp");
            if (_options.TimeoutSeconds > 0)
                client.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
            return client;
        }

        private string BuildUri(string path, IDictionary<string, string> query)
        {
            var baseUrl = (_options.BaseUrl ?? "https://openapi-eu.solaxcloud.com").TrimEnd('/');
            var uri = baseUrl + path;

            if (query == null || query.Count == 0)
                return uri;

            var parts = query
                .Where(x => !string.IsNullOrWhiteSpace(x.Value))
                .Select(x => Uri.EscapeDataString(x.Key) + "=" + Uri.EscapeDataString(x.Value));

            return uri + "?" + string.Join("&", parts);
        }

        private bool IsTokenValid()
        {
            return !string.IsNullOrWhiteSpace(_accessToken) && DateTime.UtcNow < _accessTokenExpiresUtc;
        }

        private void ValidateSolaxCredentials()
        {
            if (string.IsNullOrWhiteSpace(_options.ClientId) || string.IsNullOrWhiteSpace(_options.ClientSecret))
                throw new SolaxApiException("SOLAX_CONFIGURATION_ERROR", "SolaX credentials are not configured.", (int)HttpStatusCode.ServiceUnavailable);
        }

        private static void ValidateBusinessType(int businessType)
        {
            if (!AllowedBusinessTypes.Contains(businessType))
                throw new ArgumentException("businessType must be 1 or 4.", nameof(businessType));
        }

        private static void ValidateDeviceType(int deviceType)
        {
            if (!AllowedDeviceTypes.Contains(deviceType))
                throw new ArgumentException("deviceType must be one of 1, 2, 3, 4, 100.", nameof(deviceType));
        }

        private static void ValidatePositivePage(int? pageNo)
        {
            if (pageNo.HasValue && pageNo.Value <= 0)
                throw new ArgumentException("pageNo must be greater than 0.", nameof(pageNo));
        }

        private static void ValidateDateTypeAndDate(int dateType, string date)
        {
            if (dateType != 1 && dateType != 2)
                throw new ArgumentException("dateType must be 1 (year) or 2 (month).", nameof(dateType));

            if (string.IsNullOrWhiteSpace(date))
                throw new ArgumentException("date is required.", nameof(date));

            var value = date.Trim();
            var isValid = dateType == 1
                ? Regex.IsMatch(value, "^\\d{4}$")
                : Regex.IsMatch(value, "^\\d{4}-(0[1-9]|1[0-2])$");

            if (!isValid)
                throw new ArgumentException(dateType == 1 ? "date must be in YYYY format." : "date must be in YYYY-MM format.", nameof(date));
        }

        private static string ValidateAndNormalizeSnList(string snList)
        {
            if (string.IsNullOrWhiteSpace(snList))
                throw new ArgumentException("snList is required.", nameof(snList));

            var sns = snList.Split(',')
                .Select(x => x?.Trim())
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToList();

            if (sns.Count == 0 || sns.Count > 10)
                throw new ArgumentException("snList must contain 1 to 10 serial numbers.", nameof(snList));

            return string.Join(",", sns);
        }

        private static void ValidateRequestSnType(int deviceType, int? requestSnType)
        {
            if (!requestSnType.HasValue)
                return;

            if (deviceType != 2)
                throw new ArgumentException("requestSnType is allowed only for deviceType=2.", nameof(requestSnType));

            if (requestSnType.Value != 1 && requestSnType.Value != 2)
                throw new ArgumentException("requestSnType must be 1 or 2.", nameof(requestSnType));
        }

        private static void ValidateHistoryRange(long startTime, long endTime, int timeInterval)
        {
            if (!AllowedIntervals.Contains(timeInterval))
                throw new ArgumentException("timeInterval must be one of 5, 10, 15, 30, 60.", nameof(timeInterval));

            if (startTime < 1000000000000 || startTime > 9999999999999)
                throw new ArgumentException("startTime must be a valid 13-digit Unix timestamp in milliseconds.", nameof(startTime));

            if (endTime < 1000000000000 || endTime > 9999999999999)
                throw new ArgumentException("endTime must be a valid 13-digit Unix timestamp in milliseconds.", nameof(endTime));

            if (endTime <= startTime)
                throw new ArgumentException("endTime must be greater than startTime.", nameof(endTime));

            var start = DateTimeOffset.FromUnixTimeMilliseconds(startTime);
            var end = DateTimeOffset.FromUnixTimeMilliseconds(endTime);
            if (end - start > TimeSpan.FromHours(12))
                throw new ArgumentException("Requested history range must not exceed 12 hours.");

            var oldestAllowed = DateTimeOffset.UtcNow.AddYears(-1);
            if (start < oldestAllowed)
                throw new ArgumentException("Requested history startTime must be within one year from now.", nameof(startTime));
        }
    }

    public class SolaxOptions
    {
        public string BaseUrl { get; set; } = "https://openapi-eu.solaxcloud.com";
        public string ClientId { get; set; }
        public string ClientSecret { get; set; }
        public int TimeoutSeconds { get; set; } = 30;
    }

    public class SolaxApiException : Exception
    {
        public SolaxApiException(string code, string message, int statusCode, object details = null) : base(message)
        {
            Code = code;
            StatusCode = statusCode;
            Details = details;
        }

        public string Code { get; }
        public int StatusCode { get; }
        public object Details { get; }
    }
}
