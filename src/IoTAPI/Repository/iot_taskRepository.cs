using iot.Models;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace iot.Repository
{
    public class iot_taskRepository : Iiot_taskRepository
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;
        private readonly string _entity;
        private Iiot_calendardayRepository _iot_calendardayRepository;

        public iot_taskRepository(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
            _entity = "iot_task";
            _iot_calendardayRepository = new iot_calendardayRepository(_dbContext, _hubContext);
        }

        public async Task<ActionResult<IEnumerable<iot_task>>> Getiot_task()
        {
            return await _dbContext.iot_task.ToListAsync();
        }

        public async Task<ActionResult<iot_task>> Getiot_task(long id)
        {
            var iot_task = await _dbContext.iot_task.FindAsync(id);

            return iot_task;
        }

        public async Task<ActionResult<IEnumerable<iot_task>>> Getiot_task_devicecode(String code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return new List<iot_task>();

            var devices = await _dbContext.iot_device
                .Select(d => new { d.id, d.code, d.masterdeviceid })
                .ToListAsync();

            var deviceIds = new HashSet<long>(devices
                .Where(d => d.code == code)
                .Select(d => d.id));

            if (deviceIds.Count == 0)
                return new List<iot_task>();

            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var device in devices)
                {
                    if (device.masterdeviceid.HasValue
                        && deviceIds.Contains(device.masterdeviceid.Value)
                        && deviceIds.Add(device.id))
                    {
                        changed = true;
                    }
                }
            }

            var activeStatuses = new[] { "SCHEDULED", "ACCEPTED" };
            var tasks = await _dbContext.iot_task
                .Where(t => deviceIds.Contains(t.deviceid))
                .Where(t => !t.completed.HasValue)
                .Where(t => activeStatuses.Contains(t.taskstatusnm))
                .Include(t => t.device)
                .ToListAsync();

            return tasks;
        }

        public async Task<IActionResult> Putiot_task(long id, iot_task iot_task)
        {
            if (id != iot_task.id)
            {
                throw new ArgumentException("Provided object does not fit the ID",
                                  nameof(id));
                //return BadRequest();
            }

            _dbContext.Entry(iot_task).State = EntityState.Modified;

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!iot_taskExists(id))
                {
                    throw new InvalidOperationException("Record ("+_entity+") not found");
                    //return NotFound();
                }
                else
                {
                    throw;
                }
            }

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.UPDATE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return new NoContentResult();
        }

        public async Task<IActionResult> Putiot_task_completed(long id)
        {
            var task = await _dbContext.iot_task.FindAsync(id);
            if (task == null)
                throw new InvalidOperationException("Record (" + _entity + ") not found");

            task.completed = DateTime.UtcNow;
            task.taskstatusnm = "COMPLETED";

            return await Putiot_task(id, task);
        }

        public async Task<IActionResult> Putiot_task_accepted(long id)
        {
            var task = await _dbContext.iot_task.FindAsync(id);
            if (task == null)
                throw new InvalidOperationException("Record (" + _entity + ") not found");

            task.accepted = DateTime.UtcNow;
            task.taskstatusnm = "ACCEPTED";

            return await Putiot_task(id, task);
        }

        public async Task<IActionResult> Putiot_task_failed(long id)
        {
            var task = await _dbContext.iot_task.FindAsync(id);
            if (task == null)
                throw new InvalidOperationException("Record (" + _entity + ") not found");

            task.completed = DateTime.UtcNow;
            task.taskstatusnm = "FAILED";

            return await Putiot_task(id, task);
        }

        public Task<bool> Getiot_task_active(long workflowId, long deviceId, string command)
            => _dbContext.iot_task.AnyAsync(x => x.workflowid == workflowId
                && x.deviceid == deviceId
                && x.command == command
                && !x.completed.HasValue
                && (x.taskstatusnm == "SCHEDULED" || x.taskstatusnm == "ACCEPTED"));

        public async Task<ActionResult<iot_task>> Postiot_task(iot_task iot_task)
        {
            if (!iot_task.scheduled.HasValue)
                iot_task.scheduled = DateTime.UtcNow;

            _dbContext.iot_task.Add(iot_task);
            await _dbContext.SaveChangesAsync();

            iot_task.device = null;

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.INSERT, iot_task.id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            //return CreatedAtAction("Postiot_task", new { id = iot_task.id }, iot_task);
            return iot_task;
        }


        public async Task<ActionResult<iot_task>> Postiot_task_command(String code, String command)
        {
            var iot_task = new iot_task();

            var device = _dbContext.iot_device.Where(d => d.code == code).FirstOrDefault();

            iot_task.deviceid = device.id;
            iot_task.taskstatusnm = "SCHEDULED";
            iot_task.command = command;

            return await Postiot_task(iot_task);
        }


        public async Task<ActionResult<iot_task>> Postiot_task_devicecode(string pDeviceCode, iot_task iot_task)
        {
            // find device
            if (pDeviceCode == null)
                return null;
                //return NotFound();

            var iot_device = await _dbContext.iot_device.Where(d => d.code == pDeviceCode).FirstOrDefaultAsync();

            if (iot_device == null)
                return null;
                //return NotFound();

            if (iot_task.deviceid == null)
              iot_task.deviceid = iot_device.id;
            else
                if (iot_task.deviceid != iot_device.id)
                    throw new ArgumentException("Provided object does not fit the ID", nameof(iot_device.id));
                    //return BadRequest();

            iot_task.device = null;

            return await Postiot_task(iot_task);
        }


        public async Task<ActionResult<iot_task>> Deleteiot_task(long id)
        {
            var iot_task = await _dbContext.iot_task.FindAsync(id);
            if (iot_task == null)
            {
                throw new InvalidOperationException("Record (" + _entity + ") not found");
                //return NotFound();
            }

            _dbContext.iot_task.Remove(iot_task);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.DELETE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return iot_task;
        }

        public bool iot_taskExists(long id)
        {
            return _dbContext.iot_task.Any(e => e.id == id);
        }
    }
}