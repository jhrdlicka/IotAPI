using System;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json;

namespace currentweather.Services
{
    public class TuyaTokenService
    {
        private readonly HttpClient _httpClient;
        private readonly TuyaSignatureService _signatureService;
        private readonly TuyaOptions _options;
        private readonly SemaphoreSlim _tokenLock = new SemaphoreSlim(1, 1);
        private TuyaTokenState _tokenState;

        public TuyaTokenService(HttpClient httpClient, IConfiguration configuration, TuyaSignatureService signatureService)
        {
            _httpClient = httpClient;
            _signatureService = signatureService;
            _options = configuration.GetSection("Tuya").Get<TuyaOptions>() ?? new TuyaOptions();

            if (_options.TimeoutSeconds > 0)
                _httpClient.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds);
        }

        public string AccessId => _options.AccessId;
        public string AccessSecret => _options.AccessSecret;
        public string BaseUrl => (_options.BaseUrl ?? "https://openapi.tuyaeu.com").TrimEnd('/');
        public string ConfiguredUid => _options.Uid;

        public async Task<string> GetAccessTokenAsync()
        {
            await EnsureTokenAsync();
            return _tokenState?.AccessToken;
        }

        public async Task InvalidateTokenAsync()
        {
            await _tokenLock.WaitAsync();
            try
            {
                _tokenState = null;
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        private async Task EnsureTokenAsync()
        {
            if (IsTokenValid(_tokenState))
                return;

            await _tokenLock.WaitAsync();
            try
            {
                if (IsTokenValid(_tokenState))
                    return;

                if (!string.IsNullOrWhiteSpace(_tokenState?.RefreshToken))
                {
                    var refreshed = await TryRefreshTokenAsync(_tokenState.RefreshToken);
                    if (refreshed != null)
                    {
                        _tokenState = refreshed;
                        return;
                    }
                }

                _tokenState = await RequestInitialTokenAsync();
            }
            finally
            {
                _tokenLock.Release();
            }
        }

        private async Task<TuyaTokenState> RequestInitialTokenAsync()
        {
            var pathAndQuery = "/v1.0/token?grant_type=1";
            var response = await SendSignedTokenRequestAsync(pathAndQuery);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException($"Tuya token request failed: {(int)response.StatusCode} {response.ReasonPhrase}. Response: {body}");

            var envelope = JsonConvert.DeserializeObject<TuyaApiEnvelope<TuyaTokenResult>>(body);
            if (envelope == null || !envelope.Success || envelope.Result == null)
                throw new TuyaApiException(envelope?.Code ?? "TUYA_TOKEN_ERROR", envelope?.Message ?? "Tuya token response is invalid.");

            return ToTokenState(envelope.Result);
        }

        private async Task<TuyaTokenState> TryRefreshTokenAsync(string refreshToken)
        {
            var pathAndQuery = $"/v1.0/token/{refreshToken}";
            var response = await SendSignedTokenRequestAsync(pathAndQuery);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
                return null;

            var envelope = JsonConvert.DeserializeObject<TuyaApiEnvelope<TuyaTokenResult>>(body);
            if (envelope == null || !envelope.Success || envelope.Result == null)
                return null;

            return ToTokenState(envelope.Result);
        }

        private async Task<HttpResponseMessage> SendSignedTokenRequestAsync(string pathAndQuery)
        {
            var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var sign = _signatureService.BuildSign(
                _options.AccessId,
                _options.AccessSecret,
                accessToken: null,
                timestamp: timestamp,
                method: "GET",
                pathWithQuery: pathAndQuery,
                body: string.Empty);

            var request = new HttpRequestMessage(HttpMethod.Get, BaseUrl + pathAndQuery);
            request.Headers.Add("client_id", _options.AccessId ?? string.Empty);
            request.Headers.Add("t", timestamp);
            request.Headers.Add("sign_method", "HMAC-SHA256");
            request.Headers.Add("sign", sign);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

            return await _httpClient.SendAsync(request);
        }

        private static bool IsTokenValid(TuyaTokenState state)
        {
            if (state == null || string.IsNullOrWhiteSpace(state.AccessToken))
                return false;

            return DateTime.UtcNow < state.ExpiresAtUtc;
        }

        private static TuyaTokenState ToTokenState(TuyaTokenResult token)
        {
            var lifetime = token.ExpireTimeSeconds <= 0 ? 3600 : token.ExpireTimeSeconds;
            var expiresAt = DateTime.UtcNow.AddSeconds(lifetime - 60);
            return new TuyaTokenState
            {
                AccessToken = token.AccessToken,
                RefreshToken = token.RefreshToken,
                ExpiresAtUtc = expiresAt
            };
        }
    }
}
