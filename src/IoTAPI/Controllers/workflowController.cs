using iot.Services.Workflow;
using IotAPI.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace iot.Controllers
{
    [Route("api/workflows")]
    [ApiController]
    public class workflowController : ControllerBase
    {
        private readonly WorkflowService _workflows;

        public workflowController(WorkflowService workflows)
        {
            _workflows = workflows;
        }

        //[ApiKeyOrUserRole(UserRoles.BasicUser)]
        [AllowAnonymous]
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            return Ok(await _workflows.GetAllAsync());
        }

        //[ApiKeyOrUserRole(UserRoles.BasicUser)]
        [AllowAnonymous]
        [HttpGet("{id:long}")]
        public async Task<IActionResult> Get(long id)
        {
            var workflow = await _workflows.GetAsync(id);
            if (workflow == null)
                return NotFound();

            return Ok(workflow);
        }

//        [UserRole(UserRoles.SystemAdministrator)]
        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] WorkflowUpsertRequest request)
        {
            try
            {
                var workflow = await _workflows.CreateAsync(request);
                return CreatedAtAction(nameof(Get), new { id = workflow.id }, workflow);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPut("{id:long}")]
        public async Task<IActionResult> Update(long id, [FromBody] WorkflowUpsertRequest request)
        {
            try
            {
                var workflow = await _workflows.UpdateAsync(id, request);
                if (workflow == null)
                    return NotFound();

                return Ok(workflow);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }

        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPut("{id:long}/enable")]
        public async Task<IActionResult> Enable(long id)
        {
            if (!await _workflows.SetEnabledAsync(id, true))
                return NotFound();

            return NoContent();
        }

        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPut("{id:long}/disable")]
        public async Task<IActionResult> Disable(long id)
        {
            if (!await _workflows.SetEnabledAsync(id, false))
                return NotFound();

            return NoContent();
        }

        [UserRole(UserRoles.SystemAdministrator)]
        [HttpDelete("{id:long}")]
        public async Task<IActionResult> Delete(long id)
        {
            if (!await _workflows.DeleteAsync(id))
                return NotFound();

            return NoContent();
        }

        [UserRole(UserRoles.SystemAdministrator)]
        [HttpPost("{id:long}/evaluate")]
        public async Task<IActionResult> Evaluate(long id, [FromBody] WorkflowEvaluateRequest request)
        {
            try
            {
                var result = await _workflows.EvaluateAsync(id, request?.DryRun ?? true);
                return Ok(result);
            }
            catch (KeyNotFoundException)
            {
                return NotFound();
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
        }
    }
}
