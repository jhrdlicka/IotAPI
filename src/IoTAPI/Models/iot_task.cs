using System;
using System.Collections.Generic;

namespace iot.Models
{
    public partial class iot_task
    {
        public long id { get; set; }
        public long deviceid { get; set; }
        public string command { get; set; }
        public string taskstatusnm { get; set; }
        public DateTime? scheduled { get; set; }
        public DateTime? accepted { get; set; }
        public DateTime? completed { get; set; }
        public long? workflowid { get; set; }
        public long? workflowrunid { get; set; }

        public virtual iot_device device { get; set; }
        public virtual iot_workflow workflow { get; set; }
    }
}