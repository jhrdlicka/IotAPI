using iot.Models;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace iot.Repository
{
    public class iot_workflowRepository : Iiot_workflowRepository
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;

        public iot_workflowRepository(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
        }

        public Task<List<iot_workflow>> Getiot_workflow()
            => _dbContext.iot_workflow.AsNoTracking().OrderBy(x => x.name).ToListAsync();

        public Task<iot_workflow> Getiot_workflow(long id)
            => _dbContext.iot_workflow.FirstOrDefaultAsync(x => x.id == id);

        public async Task<iot_workflow> Postiot_workflow(iot_workflow workflow)
        {
            _dbContext.iot_workflow.Add(workflow);
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.INSERT, workflow.id);
            return workflow;
        }

        public async Task<iot_workflow> Putiot_workflow(long id, iot_workflow workflow)
        {
            if (workflow.id != id)
                throw new ArgumentException("Provided object does not fit the ID", nameof(id));

            _dbContext.Entry(workflow).State = EntityState.Modified;
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.UPDATE, id);
            return workflow;
        }

        public async Task<iot_workflow> Putiot_workflow_enabled(long id, bool enabled)
        {
            var workflow = await Getiot_workflow(id);
            if (workflow == null)
                return null;

            workflow.enabled = enabled;
            workflow.next_run_at = enabled ? DateTime.UtcNow : workflow.next_run_at;
            workflow.updated_at = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.UPDATE, id);
            return workflow;
        }

        public async Task<bool> Deleteiot_workflow(long id)
        {
            var workflow = await Getiot_workflow(id);
            if (workflow == null)
                return false;

            _dbContext.iot_workflow.Remove(workflow);
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.DELETE, id);
            return true;
        }

        public async Task<List<iot_workflow>> Putiot_workflow_lockdue(DateTime utcNow, int take)
        {
            using (var transaction = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable))
            {
                var workflows = await _dbContext.iot_workflow
                    .Where(x => x.enabled && x.next_run_at <= utcNow
                        && (x.locked_until == null || x.locked_until <= utcNow))
                    .OrderBy(x => x.next_run_at)
                    .Take(take)
                    .ToListAsync();

                foreach (var workflow in workflows)
                {
                    workflow.locked_until = utcNow.AddMinutes(5);
                    workflow.next_run_at = utcNow.AddSeconds(Math.Max(5, workflow.intervalseconds));
                }

                await _dbContext.SaveChangesAsync();
                transaction.Commit();
                foreach (var workflow in workflows)
                    await NotifyAsync(ServerUpdateHubMsg.TOperation.UPDATE, workflow.id);

                return workflows;
            }
        }

        public async Task Putiot_workflow_unlock(iot_workflow workflow)
        {
            var stored = await Getiot_workflow(workflow.id);
            if (stored == null)
                return;

            stored.locked_until = null;
            stored.next_run_at = workflow.next_run_at;
            stored.updated_at = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
            await NotifyAsync(ServerUpdateHubMsg.TOperation.UPDATE, stored.id);
        }

        private Task NotifyAsync(ServerUpdateHubMsg.TOperation operation, long id)
        {
            var message = new ServerUpdateHubMsg("iot_workflow", operation, id);
            return _hubContext.Clients.All.SendAsync(message.entity, JsonConvert.SerializeObject(message));
        }
    }
}
