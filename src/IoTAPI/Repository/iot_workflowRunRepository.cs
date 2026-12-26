using iot.Models;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace iot.Repository
{
    public class iot_workflowRunRepository : Iiot_workflowRunRepository
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;

        public iot_workflowRunRepository(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
        }

        public Task<List<iot_workflow_run>> Getiot_workflow_run(long workflowId, int take)
            => _dbContext.iot_workflow_run.AsNoTracking()
                .Where(x => x.workflowid == workflowId)
                .OrderByDescending(x => x.started_at)
                .Take(take)
                .ToListAsync();

        public async Task<iot_workflow_run> Postiot_workflow_run(iot_workflow_run run)
        {
            _dbContext.iot_workflow_run.Add(run);
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.INSERT, run.id);
            return run;
        }

        public async Task<iot_workflow_run> Putiot_workflow_run(long id, iot_workflow_run run)
        {
            if (run.id != id)
                throw new ArgumentException("Provided object does not fit the ID", nameof(id));

            _dbContext.Entry(run).State = EntityState.Modified;
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.UPDATE, id);
            return run;
        }

        private Task NotifyAsync(ServerUpdateHubMsg.TOperation operation, long id)
        {
            var message = new ServerUpdateHubMsg("iot_workflow_run", operation, id);
            return _hubContext.Clients.All.SendAsync(message.entity, JsonConvert.SerializeObject(message));
        }
    }
}
