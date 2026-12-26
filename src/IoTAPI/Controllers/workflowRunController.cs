using iot.Services.Workflow;
using IotAPI.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace iot.Controllers
{
    [UserRole(UserRoles.SystemAdministrator)]
    [Route("api/workflows/{workflowId:long}/runs")]
    [ApiController]
    public class workflowRunController : ControllerBase
    {
        private readonly WorkflowService _workflows;

        public workflowRunController(WorkflowService workflows)
        {
            _workflows = workflows;
        }

        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet]
        public async Task<IActionResult> GetAll(long workflowId, [FromQuery] int take = 50)
        {
            if (await _workflows.GetAsync(workflowId) == null)
                return NotFound();

            return Ok(await _workflows.GetRunsAsync(workflowId, take));
        }
    }
}
