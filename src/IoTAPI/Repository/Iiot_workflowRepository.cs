using iot.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace iot.Repository
{
    public interface Iiot_workflowRepository
    {
        Task<List<iot_workflow>> Getiot_workflow();
        Task<iot_workflow> Getiot_workflow(long id);
        Task<iot_workflow> Postiot_workflow(iot_workflow workflow);
        Task<iot_workflow> Putiot_workflow(long id, iot_workflow workflow);
        Task<iot_workflow> Putiot_workflow_enabled(long id, bool enabled);
        Task<bool> Deleteiot_workflow(long id);
        Task<List<iot_workflow>> Putiot_workflow_lockdue(DateTime utcNow, int take);
        Task Putiot_workflow_unlock(iot_workflow workflow);
    }
}
