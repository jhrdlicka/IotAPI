using System;

namespace iot.Models
{
    public partial class iot_workflow_state
    {
        public long workflowid { get; set; }
        public string node_key { get; set; }
        public bool? last_result { get; set; }
        public DateTime? condition_since { get; set; }
        public DateTime? last_action_at { get; set; }
        public long? last_sample_id { get; set; }
        public decimal? last_sample_value { get; set; }
        public DateTime? last_sample_at { get; set; }
        public string state_json { get; set; }
        public DateTime updated_at { get; set; }

        public virtual iot_workflow workflow { get; set; }
    }
}
