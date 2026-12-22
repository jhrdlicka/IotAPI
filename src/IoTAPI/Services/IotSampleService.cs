using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using iot.Models;
using iot.Repository;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;

namespace iot.Services
{
    public class IotSampleService
    {
        private readonly Iiot_sampleRepository _sampleRepository;
        private readonly iot_deviceRepository _deviceRepository;
        private readonly ILogger<IotSampleService> _logger;

        public const int MaxBatchItems = 500;

        public IotSampleService(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext, ILogger<IotSampleService> logger)
        {
            _sampleRepository = new iot_sampleRepository(dbContext, hubContext);
            _deviceRepository = new iot_deviceRepository(dbContext, hubContext);
            _logger = logger;
        }

        public async Task<ActionResult<iot_sample>> SaveByDeviceCodeAsync(
            string deviceCode,
            iot_sample sample,
            bool createDeviceIfNotExists = false)
        {
            if (string.IsNullOrWhiteSpace(deviceCode))
                throw new ArgumentException("Device code is required.", nameof(deviceCode));

            if (sample == null)
                throw new ArgumentNullException(nameof(sample));

            var deviceResult = await _deviceRepository.Getiot_device_getorcreatebycode(
                deviceCode,
                createDeviceIfNotExists);
            var device = deviceResult.Value;

            if (device == null)
                return null;

            if (sample.deviceid == null)
                sample.deviceid = device.id;
            else if (sample.deviceid != device.id)
                throw new ArgumentException("Provided object does not fit the device ID", nameof(sample.deviceid));

            return await _sampleRepository.Postiot_sample(sample);
        }

        public async Task<IotSampleBatchResponse> SaveBatchAsync(IotSampleBatchRequest request)
        {
            if (request == null)
                throw new ArgumentException("Request body is required.");

            if (string.IsNullOrWhiteSpace(request.Timestamp))
                throw new ArgumentException("timestamp is required.", nameof(request.Timestamp));

            if (!TryParseUtcTimestamp(request.Timestamp, out var timestamp))
                throw new ArgumentException("timestamp must be a valid ISO 8601 date and time.", nameof(request.Timestamp));

            if (request.Samples == null || request.Samples.Count == 0)
                throw new ArgumentException("samples must be a non-empty array.", nameof(request.Samples));

            if (request.Samples.Count > MaxBatchItems)
                throw new IotSampleBatchPayloadTooLargeException(MaxBatchItems);

            var duplicateCodes = request.Samples
                .Where(x => x != null && !string.IsNullOrWhiteSpace(x.DeviceCode))
                .GroupBy(x => x.DeviceCode.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();

            if (duplicateCodes.Count > 0)
                throw new ArgumentException("Duplicate DeviceCode values are not allowed: " + string.Join(", ", duplicateCodes));

            var response = new IotSampleBatchResponse
            {
                Status = "success",
                Received = request.Samples.Count
            };

            foreach (var item in request.Samples)
            {
                var deviceCode = item?.DeviceCode?.Trim();

                if (string.IsNullOrWhiteSpace(deviceCode))
                {
                    response.Rejected++;
                    response.Results.Add(new IotSampleBatchItemResponse
                    {
                        DeviceCode = deviceCode,
                        Success = false,
                        Error = "DeviceCode is required"
                    });
                    continue;
                }

                if (!TryParseDecimal(item.Value, out var value))
                {
                    response.Rejected++;
                    response.Results.Add(new IotSampleBatchItemResponse
                    {
                        DeviceCode = deviceCode,
                        Success = false,
                        Error = "Value must be a finite numeric value"
                    });
                    continue;
                }

                try
                {
                    var result = await SaveByDeviceCodeAsync(
                        deviceCode,
                        new iot_sample
                        {
                            timestamp = timestamp,
                            value = value
                        },
                        false);

                    if (result?.Value == null)
                    {
                        response.Rejected++;
                        response.Results.Add(new IotSampleBatchItemResponse
                        {
                            DeviceCode = deviceCode,
                            Success = false,
                            Error = "Device not found"
                        });
                    }
                    else
                    {
                        response.Accepted++;
                        response.Results.Add(new IotSampleBatchItemResponse
                        {
                            DeviceCode = deviceCode,
                            Success = true
                        });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to store batch sample for DeviceCode {DeviceCode}", deviceCode);
                    response.Rejected++;
                    response.Results.Add(new IotSampleBatchItemResponse
                    {
                        DeviceCode = deviceCode,
                        Success = false,
                        Error = "Database or processing error"
                    });
                }
            }

            if (response.Accepted == 0)
                response.Status = "error";
            else if (response.Rejected > 0)
                response.Status = "partial";

            return response;
        }

        private static bool TryParseUtcTimestamp(string value, out DateTime utcTimestamp)
        {
            utcTimestamp = DateTime.MinValue;

            var normalized = value?.Trim();
            if (string.IsNullOrWhiteSpace(normalized)
                || !normalized.Contains("T")
                || !normalized.EndsWith("Z", StringComparison.OrdinalIgnoreCase)
                    && !Regex.IsMatch(normalized, @"[+-]\d{2}:?\d{2}$"))
                return false;

            if (!DateTimeOffset.TryParse(
                normalized,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var parsed))
                return false;

            utcTimestamp = parsed.UtcDateTime;
            return utcTimestamp != DateTime.MinValue;
        }

        private static bool TryParseDecimal(JToken value, out decimal result)
        {
            result = 0m;

            if (value == null || value.Type != JTokenType.Integer && value.Type != JTokenType.Float)
                return false;

            if (!decimal.TryParse(
                value.ToString(Newtonsoft.Json.Formatting.None),
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out result))
                return false;

            return true;
        }
    }

    public class IotSampleBatchPayloadTooLargeException : Exception
    {
        public IotSampleBatchPayloadTooLargeException(int maximumItems)
            : base($"The batch cannot contain more than {maximumItems} samples.")
        {
            MaximumItems = maximumItems;
        }

        public int MaximumItems { get; }
    }
}
