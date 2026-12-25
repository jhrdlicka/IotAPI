using iot.Models;
using iot.Repository;
using IotAPI.Middleware;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace iot.Controllers
{
    [EnableCors]
    [Route("api/[controller]")]
    [ApiController]
    public class iot_deviceController : ControllerBase
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;
        private Iiot_deviceRepository _iot_deviceRepository;

        public iot_deviceController(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
            _iot_deviceRepository = new iot_deviceRepository(_dbContext, _hubContext);
        }

        // GET: api/iot_device
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<iot_device>>> Getiot_device()
        {
            return await _iot_deviceRepository.Getiot_device();
        }

        // GET: api/iot_device/5
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet("{id}")]
        public async Task<ActionResult<iot_device>> Getiot_device(long id)
        {
            return await _iot_deviceRepository.Getiot_device(id);
        }

        // PUT: api/iot_device/5
        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPut("{id}")]
        public async Task<ActionResult<iot_device>> Putiot_device(long id, iot_device iot_device)
        {
            return await _iot_deviceRepository.Putiot_device(id, iot_device);
        }

        // POST: api/iot_device
        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPost]
        public async Task<ActionResult<iot_device>> Postiot_device(iot_device iot_device)
        {
            return await _iot_deviceRepository.Postiot_device(iot_device);
        }


        // POST: api/iot_device/copy/5/100
        // create a new device, copy attributes from {sourceid} and reconnect it to {masterdeviceid}. It also copies subdevices of {sourceid} and attaches them under the new device
        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPost("copy/{sourceid}/{masterdeviceid}")]
        public async Task<ActionResult<iot_device>> Copyiot_device(long sourceid, long? masterdeviceid)
        {
            return await _iot_deviceRepository.Copyiot_device(sourceid, masterdeviceid);
        }

        // DELETE: api/iot_device/5
        [UserRole(UserRoles.SystemAdministrator)]   
        [HttpDelete("{id}")]
        public async Task<ActionResult<iot_device>> Deleteiot_device(long id)
        {
            return await _iot_deviceRepository.Deleteiot_device(id);
        }
    }
}

