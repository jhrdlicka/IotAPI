using System;
using System.Collections.Generic;

namespace iot.Models
{
    public partial class iot_workflow
    {
        public long id { get; set; }
        public string name { get; set; }
        public string description { get; set; }
        public bool enabled { get; set; }
        public string definitionjson { get; set; }
        public int intervalseconds { get; set; }
        public string timezone { get; set; }
        public DateTime next_run_at { get; set; }
        public DateTime? locked_until { get; set; }
        public DateTime created_at { get; set; }
        public DateTime updated_at { get; set; }

        public virtual ICollection<iot_workflow_state> states { get; set; } = new HashSet<iot_workflow_state>();
        public virtual ICollection<iot_workflow_run> runs { get; set; } = new HashSet<iot_workflow_run>();
    }
}
