using iot.Models;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace iot.Repository
{
    public class iot_workflowStateRepository : Iiot_workflowStateRepository
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;

        public iot_workflowStateRepository(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
        }

        public Task<List<iot_workflow_state>> Getiot_workflow_state(long workflowId)
            => _dbContext.iot_workflow_state
                .Where(x => x.workflowid == workflowId)
                .OrderBy(x => x.node_key)
                .ToListAsync();

        public async Task<iot_workflow_state> Postiot_workflow_state(iot_workflow_state state)
        {
            _dbContext.iot_workflow_state.Add(state);
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.INSERT, state.workflowid);
            return state;
        }

        public async Task<iot_workflow_state> Putiot_workflow_state(iot_workflow_state state)
        {
            _dbContext.Entry(state).State = EntityState.Modified;
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.UPDATE, state.workflowid);
            return state;
        }

        private Task NotifyAsync(ServerUpdateHubMsg.TOperation operation, long id)
        {
            var message = new ServerUpdateHubMsg("iot_workflow_state", operation, id);
            return _hubContext.Clients.All.SendAsync(message.entity, JsonConvert.SerializeObject(message));
        }
    }
}
