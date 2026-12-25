using IotAPI.Middleware;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ker.Controllers
{

    [EnableCors]
    [Route("api/[controller]")]
    [ApiController]
    public class ker_referenceController : ControllerBase
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;
        private readonly string _entity;

        public ker_referenceController(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
            _entity = "ker_reference";
        }

        // GET: api/ker_reference
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ker_reference>>> Getker_reference()
        {
            return await _dbContext.ker_reference.ToListAsync();
        }

        // GET: api/ker_reference/5
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet("{id}")]
        public async Task<ActionResult<ker_reference>> Getker_reference(long id)
        {
            var ker_reference = await _dbContext.ker_reference.FindAsync(id);

            if (ker_reference == null)
            {
                return NotFound();
            }

            return ker_reference;
        }

        // GET: api/ker_reference/reftabnm/5
        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet("reftabnm/{reftabnm}")]
        public async Task<ActionResult<IEnumerable<ker_reference>>> Getker_reference_reftabnm(string reftabnm)
        {
            return await _dbContext.ker_reference
                .Where(e => e.reftabnm == reftabnm)
                .ToListAsync();
        }


        // PUT: api/ker_reference/5
        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPut("{id}")]
        public async Task<IActionResult> Putker_reference(long id, ker_reference ker_reference)
        {
            if (id != ker_reference.id)
            {
                return BadRequest();
            }

            _dbContext.Entry(ker_reference).State = EntityState.Modified;

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ker_referenceExists(id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.UPDATE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return NoContent();
        }

        // POST: api/ker_reference
        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPost]
        public async Task<ActionResult<ker_reference>> Postker_reference(ker_reference ker_reference)
        {
            _dbContext.ker_reference.Add(ker_reference);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.INSERT, ker_reference.id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return CreatedAtAction("Getker_reference", new { id = ker_reference.id }, ker_reference);
        }

        // DELETE: api/ker_reference/5
        [UserRole(UserRoles.SystemAdministrator)]
        [HttpDelete("{id}")]
        public async Task<ActionResult<ker_reference>> Deleteker_reference(long id)
        {
            var ker_reference = await _dbContext.ker_reference.FindAsync(id);
            if (ker_reference == null)
            {
                return NotFound();
            }

            _dbContext.ker_reference.Remove(ker_reference);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.DELETE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return ker_reference;
        }

        private bool ker_referenceExists(long id)
        {
            return _dbContext.ker_reference.Any(e => e.id == id);
        }
    }
}

