using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;

namespace currentweather.Services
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
            var result = await _apiClient.GetAsync<List<TuyaStatusItem>>($"/v1.0/iot-03/devices/{deviceId}/status");
            return result ?? new List<TuyaStatusItem>();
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

        private static void ValidateDeviceId(string deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId))
                throw new ArgumentException("deviceId is required.", nameof(deviceId));
        }
    }
}
