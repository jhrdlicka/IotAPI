using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace iot.Models
{
    public class IotSampleBatchRequest
    {
        [JsonProperty("timestamp")]
        public string Timestamp { get; set; }

        [JsonProperty("samples")]
        public List<IotSampleBatchItemRequest> Samples { get; set; }
    }

    public class IotSampleBatchItemRequest
    {
        [JsonProperty("deviceCode")]
        public string DeviceCode { get; set; }

        [JsonProperty("value")]
        public JToken Value { get; set; }
    }

    public class IotSampleBatchResponse
    {
        [JsonProperty("status")]
        public string Status { get; set; }

        [JsonProperty("received")]
        public int Received { get; set; }

        [JsonProperty("accepted")]
        public int Accepted { get; set; }

        [JsonProperty("rejected")]
        public int Rejected { get; set; }

        [JsonProperty("results")]
        public List<IotSampleBatchItemResponse> Results { get; set; } = new List<IotSampleBatchItemResponse>();

        [JsonProperty("error")]
        public IotSampleBatchError Error { get; set; }
    }

    public class IotSampleBatchItemResponse
    {
        [JsonProperty("deviceCode")]
        public string DeviceCode { get; set; }

        [JsonProperty("success")]
        public bool Success { get; set; }

        [JsonProperty("error")]
        public string Error { get; set; }
    }

    public class IotSampleBatchError
    {
        [JsonProperty("code")]
        public string Code { get; set; }

        [JsonProperty("message")]
        public string Message { get; set; }
    }
}
