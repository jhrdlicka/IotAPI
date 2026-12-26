using iot.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace iot.Repository
{
    public interface Iiot_workflowStateRepository
    {
        Task<List<iot_workflow_state>> Getiot_workflow_state(long workflowId);
        Task<iot_workflow_state> Postiot_workflow_state(iot_workflow_state state);
        Task<iot_workflow_state> Putiot_workflow_state(iot_workflow_state state);
    }
}
