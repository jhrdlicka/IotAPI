using iot.Models;
using iot.Repository;
using IotAPI.Middleware;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace iot.Controllers
{
    [EnableCors]
    [Route("api/[controller]")]
    [ApiController]
    public class iot_calendardayController : ControllerBase
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;
        private Iiot_calendardayRepository _iot_calendardayRepository;

        public iot_calendardayController(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
            _iot_calendardayRepository = new iot_calendardayRepository(_dbContext, _hubContext);

        }

        // GET: api/iot_calendarday
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<iot_calendarday>>> Getiot_calendarday()
        {
            return await _iot_calendardayRepository.Getiot_calendarday();
        }

        // GET: api/iot_calendarday/5
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet("{id}")]
        public async Task<ActionResult<iot_calendarday>> Getiot_calendarday(long id)
        {
            if (!await _iot_calendardayRepository.Getiot_calendarday(id, out var iot_calendarday))
            {
                return NotFound();
            }

            return Ok(iot_calendarday);
        }

        // PUT: api/iot_calendarday/5
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpPut("{id}")]
        public async Task<ActionResult<iot_calendarday>> Putiot_calendarday(long id, iot_calendarday iot_calendarday)
        {
            return await _iot_calendardayRepository.Putiot_calendarday(id, iot_calendarday);
        }

        // POST: api/iot_calendarday
        [ApiKeyOrUserRole(UserRoles.SystemAdministrator)]
        [HttpPost]
        public async Task<ActionResult<iot_calendarday>> Postiot_calendarday(iot_calendarday iot_calendarday)
        {
            return await _iot_calendardayRepository.Postiot_calendarday(iot_calendarday);
        }

        // POST: api/iot_calendarday/getorcreatebydate/2021-01-18
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpPost("getorcreatebydate/{pDate}")]
        public async Task<ActionResult<iot_calendarday>> Getiot_calendarday_getorcreatebydate(String pDate)
        {
            return await _iot_calendardayRepository.Getiot_calendarday_getorcreatebydate(pDate);
        }


        // DELETE: api/iot_calendarday/5
        [ApiKeyOrUserRole(UserRoles.SystemAdministrator)]
        [HttpDelete("{id}")]
        public async Task<ActionResult<iot_calendarday>> Deleteiot_calendarday(long id)
        {
            return await _iot_calendardayRepository.Deleteiot_calendarday(id);
        }
    }
}