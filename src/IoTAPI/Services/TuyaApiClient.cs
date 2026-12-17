using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using iot.Models;

namespace iot.Services
{
    public class TuyaApiClient
    {
        private readonly HttpClient _httpClient;
        private readonly TuyaSignatureService _signatureService;
        private readonly TuyaTokenService _tokenService;

        public TuyaApiClient(HttpClient httpClient, TuyaSignatureService signatureService, TuyaTokenService tokenService)
        {
            _httpClient = httpClient;
            _signatureService = signatureService;
            _tokenService = tokenService;
        }

        public async Task<T> GetAsync<T>(string pathAndQuery)
        {
            return await SendAsync<T>(HttpMethod.Get, pathAndQuery, null);
        }

        public async Task<T> PostAsync<T>(string pathAndQuery, object payload)
        {
            return await SendAsync<T>(HttpMethod.Post, pathAndQuery, payload);
        }

        private async Task<T> SendAsync<T>(HttpMethod method, string pathAndQuery, object payload)
        {
            var body = payload == null ? string.Empty : JsonConvert.SerializeObject(payload);
            var response = await SendSignedAsync(method, pathAndQuery, body);

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await _tokenService.InvalidateTokenAsync();
                response = await SendSignedAsync(method, pathAndQuery, body);
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Tuya API call failed: {(int)response.StatusCode} {response.ReasonPhrase}. Response: {responseBody}");

            var envelope = JsonConvert.DeserializeObject<TuyaApiEnvelope<T>>(responseBody);
            if (envelope == null)
                throw new TuyaApiException("TUYA_RESPONSE_INVALID", "Tuya response could not be parsed.");

            if (!envelope.Success)
                throw new TuyaApiException(envelope.Code ?? "TUYA_ERROR", envelope.Message ?? "Tuya API returned unsuccessful response.");

            return envelope.Result;
        }

        private async Task<HttpResponseMessage> SendSignedAsync(HttpMethod method, string pathAndQuery, string body)
        {
            var accessToken = await _tokenService.GetAccessTokenAsync();
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var sign = _signatureService.BuildSign(
                _tokenService.AccessId,
                _tokenService.AccessSecret,
                accessToken,
                timestamp,
                method.Method,
                pathAndQuery,
                body);

            var request = new HttpRequestMessage(method, _tokenService.BaseUrl + pathAndQuery);
            request.Headers.Add("client_id", _tokenService.AccessId ?? string.Empty);
            request.Headers.Add("t", timestamp);
            request.Headers.Add("sign_method", "HMAC-SHA256");
            request.Headers.Add("sign", sign);
            request.Headers.Add("access_token", accessToken ?? string.Empty);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            if (method != HttpMethod.Get)
                request.Content = new StringContent(body ?? string.Empty, Encoding.UTF8, "application/json");

            return await _httpClient.SendAsync(request);
        }
    }
}

