using iot.Services.Workflow;
using IotAPI.Middleware;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;

namespace iot.Controllers
{
    [UserRole(UserRoles.SystemAdministrator)]
    [Route("api/workflows/{workflowId:long}/state")]
    [ApiController]
    public class workflowStateController : ControllerBase
    {
        private readonly WorkflowService _workflows;

        public workflowStateController(WorkflowService workflows)
        {
            _workflows = workflows;
        }

        [ApiKeyOrUserRole(UserRoles.BasicUser)]
        [HttpGet]
        public async Task<IActionResult> GetAll(long workflowId)
        {
            if (await _workflows.GetAsync(workflowId) == null)
                return NotFound();

            return Ok(await _workflows.GetStateAsync(workflowId));
        }
    }
}
