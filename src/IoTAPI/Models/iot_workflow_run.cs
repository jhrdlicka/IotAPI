using System;

namespace iot.Models
{
    public partial class iot_workflow_run
    {
        public long id { get; set; }
        public long workflowid { get; set; }
        public DateTime started_at { get; set; }
        public DateTime? finished_at { get; set; }
        public string status { get; set; }
        public bool? condition_result { get; set; }
        public string snapshot_json { get; set; }
        public string error_message { get; set; }
        public long? created_task_id { get; set; }

        public virtual iot_workflow workflow { get; set; }
        public virtual iot_task created_task { get; set; }
    }
}
