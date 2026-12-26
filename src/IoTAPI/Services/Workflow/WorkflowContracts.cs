using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;

namespace iot.Services.Workflow
{
    public class WorkflowDefinition
    {
        [JsonProperty("operator")]
        public string Operator { get; set; } = "all";

        [JsonProperty("conditions")]
        public List<JObject> Conditions { get; set; } = new List<JObject>();

        [JsonProperty("trigger")]
        public WorkflowTrigger Trigger { get; set; } = new WorkflowTrigger();

        [JsonProperty("actions")]
        public List<JObject> Actions { get; set; } = new List<JObject>();
    }

    public class WorkflowTrigger
    {
        [JsonProperty("mode")]
        public string Mode { get; set; } = "on_transition";

        [JsonProperty("cooldownSeconds")]
        public int CooldownSeconds { get; set; } = 3600;
    }

    public class WorkflowEvaluation
    {
        public bool? Result { get; set; }
        public List<ConditionEvaluation> Conditions { get; set; } = new List<ConditionEvaluation>();
        public DateTime EvaluatedAtUtc { get; set; }
        public bool WouldCreateAction { get; set; }
        public JObject Snapshot => JObject.FromObject(this);
    }

    public class ConditionEvaluation
    {
        public string Key { get; set; }
        public string Type { get; set; }
        public bool? Result { get; set; }
        public string Reason { get; set; }
        public decimal? Value { get; set; }
        public decimal? PreviousValue { get; set; }
        public long? SampleId { get; set; }
        public DateTime? SampleTimestampUtc { get; set; }
        public JObject State { get; set; }
    }

    public class WorkflowUpsertRequest
    {
        public string Name { get; set; }
        public string Description { get; set; }
        public bool Enabled { get; set; } = true;
        public int IntervalSeconds { get; set; } = 60;
        public string Timezone { get; set; } = "UTC";
        public JObject Definition { get; set; }
    }

    public class WorkflowEvaluateRequest
    {
        public bool DryRun { get; set; } = true;
    }
}
