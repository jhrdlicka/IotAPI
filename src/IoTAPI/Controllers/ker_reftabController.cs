using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.Authorization;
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
    [AllowAnonymous]
    //    [Authorize(Policy = "PCMUsersOnly")]
    [Authorize]
    [EnableCors]
    [Route("api/[controller]")]
    [ApiController]
    public class ker_reftabController : ControllerBase
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;
        private readonly string _entity;

        public ker_reftabController(DBContext dbContext , IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
            _entity = "ker_reftab";

        }

        // GET: api/ker_reftab
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ker_reftab>>> Getker_reftab()
        {
            return await _dbContext.ker_reftab.ToListAsync();
        }

        // GET: api/ker_reftab/5
        [HttpGet("{id}")]
        public async Task<ActionResult<ker_reftab>> Getker_reftab(long id)
        {
            var ker_reftab = await _dbContext.ker_reftab.FindAsync(id);

            if (ker_reftab == null)
            {
                return NotFound();
            }

            return ker_reftab;
        }

        // PUT: api/ker_reftab/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPut("{id}")]
        public async Task<IActionResult> Putker_reftab(long id, ker_reftab ker_reftab)
        {
            if (id != ker_reftab.id)
            {
                return BadRequest();
            }

            _dbContext.Entry(ker_reftab).State = EntityState.Modified;

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ker_reftabExists(id))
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

        // POST: api/ker_reftab
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPost]
        public async Task<ActionResult<ker_reftab>> Postker_reftab(ker_reftab ker_reftab)
        {
            _dbContext.ker_reftab.Add(ker_reftab);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.INSERT, ker_reftab.id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return CreatedAtAction("Getker_reftab", new { id = ker_reftab.id }, ker_reftab);
        }

        // DELETE: api/ker_reftab/5
        [HttpDelete("{id}")]
        public async Task<ActionResult<ker_reftab>> Deleteker_reftab(long id)
        {
            var ker_reftab = await _dbContext.ker_reftab.FindAsync(id);
            if (ker_reftab == null)
            {
                return NotFound();
            }

            _dbContext.ker_reftab.Remove(ker_reftab);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.DELETE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return ker_reftab;
        }

        private bool ker_reftabExists(long id)
        {
            return _dbContext.ker_reftab.Any(e => e.id == id);
        }
    }
}