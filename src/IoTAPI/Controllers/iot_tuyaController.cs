using System;
using System.Threading.Tasks;
using iot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;

namespace iot.Controllers
{
    [EnableCors]
    [Authorize]
    [Route("api/[controller]")]
    [ApiController]
    public class iot_tuyaController : ControllerBase
    {
        private readonly TuyaDeviceService _tuya;
        private readonly TuyaSamplerService _sampler;

        public iot_tuyaController(TuyaDeviceService tuya, TuyaSamplerService sampler)
        {
            _tuya = tuya;
            _sampler = sampler;
        }

        [AllowAnonymous]
        [HttpGet("devices")]
        public async Task<IActionResult> GetDevices()
        {
            try
            {
                var devices = await _tuya.GetDevicesAsync();
                return Ok(new ApiSuccessResponse<object> { Data = devices });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/status")]
        public async Task<IActionResult> GetDeviceStatus(string deviceId)
        {
            try
            {
                var status = await _tuya.GetDeviceStatusAsync(deviceId);
                return Ok(new ApiSuccessResponse<object> { Data = status });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/functions")]
        public async Task<IActionResult> GetDeviceFunctions(string deviceId)
        {
            try
            {
                var functions = await _tuya.GetDeviceFunctionsAsync(deviceId);
                return Ok(new ApiSuccessResponse<object> { Data = functions });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [HttpPost("devices/{deviceId}/commands")]
        public async Task<IActionResult> SendCommands(string deviceId, [FromBody] TuyaCommandsRequest request)
        {
            try
            {
                var result = await _tuya.SendCommandsAsync(deviceId, request);
                return Ok(new ApiSuccessResponse<object> { Data = result });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpPost("status-to-samples")]
        public async Task<IActionResult> SaveStatusToSamples()
        {
            try
            {
                var result = await _sampler.SaveSamplesAsync();
                return Ok(new ApiSuccessResponse<object> { Data = result });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        private IActionResult HandleError(Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException)
            {
                return BadRequest(new ApiErrorResponse
                {
                    Error = new ApiErrorDetail { Code = "VALIDATION_ERROR", Message = ex.Message }
                });
            }

            if (ex is TuyaApiException tex)
            {
                return StatusCode(502, new ApiErrorResponse
                {
                    Error = new ApiErrorDetail { Code = tex.Code ?? "TUYA_ERROR", Message = tex.Message }
                });
            }

            return StatusCode(502, new ApiErrorResponse
            {
                Error = new ApiErrorDetail { Code = "UPSTREAM_ERROR", Message = ex.Message }
            });
        }
    }
}

