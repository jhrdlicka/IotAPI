using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ker.Models;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Authorization;
using ker.Hubs;
using Microsoft.AspNetCore.SignalR;
using Newtonsoft.Json;

namespace ker.Controllers
{
    [AllowAnonymous]
    //    [Authorize(Policy = "PCMUsersOnly")]
    [Authorize]
    [EnableCors]
    [Route("api/[controller]")]
    [ApiController]
    public class doc_documentController : ControllerBase
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;
        private readonly string _entity;

        public doc_documentController(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
            _entity = "doc_document";

        }

        // GET: api/doc_document
        [HttpGet]
        public async Task<ActionResult<IEnumerable<doc_document>>> Getdoc_document()
        {
            return await _dbContext.doc_document.ToListAsync();
        }

        // GET: api/doc_document/5
        [HttpGet("{id}")]
        public async Task<ActionResult<doc_document>> Getdoc_document(long id)
        {
            var doc_document = await _dbContext.doc_document.FindAsync(id);

            if (doc_document == null)
            {
                return NotFound();
            }

            return doc_document;
        }

        // PUT: api/doc_document/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPut("{id}")]
        public async Task<IActionResult> Putdoc_document(long id, doc_document doc_document)
        {
            if (id != doc_document.id)
            {
                return BadRequest();
            }

            _dbContext.Entry(doc_document).State = EntityState.Modified;

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!doc_documentExists(id))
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

        // POST: api/doc_document
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPost]
        public async Task<ActionResult<doc_document>> Postdoc_document(doc_document doc_document)
        {
            _dbContext.doc_document.Add(doc_document);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.INSERT, doc_document.id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return CreatedAtAction("Getdoc_document", new { id = doc_document.id }, doc_document);
        }

        // DELETE: api/doc_document/5
        [HttpDelete("{id}")]
        public async Task<ActionResult<doc_document>> Deletedoc_document(long id)
        {
            var doc_document = await _dbContext.doc_document.FindAsync(id);
            if (doc_document == null)
            {
                return NotFound();
            }

            _dbContext.doc_document.Remove(doc_document);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.DELETE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return doc_document;
        }

        private bool doc_documentExists(long id)
        {
            return _dbContext.doc_document.Any(e => e.id == id);
        }
    }
}
