using System;
using System.Threading.Tasks;
using currentweather.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace currentweather.Controllers
{
    public class SetDhwOperatingModeRequest
    {
        public string Mode { get; set; }
        public int? Code { get; set; }
    }

    [EnableCors]
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class iot_bragerController : ControllerBase
    {
        private readonly BragerService _brager;

        public iot_bragerController(BragerService brager)
        {
            _brager = brager;
        }

        // GET api/iot_brager/status
        [AllowAnonymous]
        [HttpGet("status")]
        public async Task<IActionResult> Status()
        {
            try
            {
                var status = await _brager.GetStatusAsync();
                return Ok(status);
            }
            catch (Exception ex)
            {
                return StatusCode(502, new { error = "Brager API unavailable", detail = ex.Message });
            }
        }

        // POST api/iot_brager/status-to-samples
        [AllowAnonymous]
        [HttpPost("status-to-samples")]
        public async Task<IActionResult> SaveStatusAsSamples()
        {
            try
            {
                var result = await _brager.SaveStatusAsSamplesAsync();
                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(502, new { error = "Brager API unavailable", detail = ex.Message });
            }
        }

        // POST api/iot_brager/dhw-operating-mode
        [HttpPost("dhw-operating-mode")]
        public async Task<IActionResult> SetDhwOperatingMode([FromBody] SetDhwOperatingModeRequest request)
        {
            if (request == null)
                return BadRequest(new { error = "Request body is required." });

            try
            {
                await _brager.SetDhwOperatingModeAsync(request.Mode, request.Code);
                return Ok(new { success = true });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(502, new { error = "Brager API unavailable", detail = ex.Message });
            }
        }
    }
}
