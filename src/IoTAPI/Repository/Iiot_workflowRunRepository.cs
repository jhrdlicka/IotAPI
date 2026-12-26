using iot.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace iot.Repository
{
    public interface Iiot_workflowRunRepository
    {
        Task<List<iot_workflow_run>> Getiot_workflow_run(long workflowId, int take);
        Task<iot_workflow_run> Postiot_workflow_run(iot_workflow_run run);
        Task<iot_workflow_run> Putiot_workflow_run(long id, iot_workflow_run run);
    }
}
