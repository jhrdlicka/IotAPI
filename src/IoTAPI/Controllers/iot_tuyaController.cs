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

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/specifications")]
        public async Task<IActionResult> GetDeviceSpecifications(string deviceId)
        {
            try
            {
                var specifications = await _tuya.GetDeviceSpecificationsAsync(deviceId);
                return Ok(new ApiSuccessResponse<object> { Data = specifications });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/logs")]
        public async Task<IActionResult> GetDeviceLogs(string deviceId)
        {
            try
            {
                var logs = await _tuya.GetDeviceLogsAsync(deviceId);
                return Ok(new ApiSuccessResponse<object> { Data = logs });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/types")]
        public async Task<IActionResult> GetStatisticsTypes(string deviceId, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsTypesAsync(deviceId, code);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/total")]
        public async Task<IActionResult> GetStatisticsTotal(string deviceId, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsTotalAsync(deviceId, code);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/quarters")]
        public async Task<IActionResult> GetStatisticsQuarters(string deviceId, [FromQuery(Name = "start_time")] string startTime, [FromQuery(Name = "end_time")] string endTime, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsSeriesAsync(deviceId, "quarters", startTime, endTime, code);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/hours")]
        public async Task<IActionResult> GetStatisticsHours(string deviceId, [FromQuery(Name = "start_time")] string startTime, [FromQuery(Name = "end_time")] string endTime, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsSeriesAsync(deviceId, "hours", startTime, endTime, code);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/days")]
        public async Task<IActionResult> GetStatisticsDays(string deviceId, [FromQuery(Name = "start_time")] string startTime, [FromQuery(Name = "end_time")] string endTime, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsSeriesAsync(deviceId, "days", startTime, endTime, code);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/weeks")]
        public async Task<IActionResult> GetStatisticsWeeks(string deviceId, [FromQuery(Name = "start_time")] string startTime, [FromQuery(Name = "end_time")] string endTime, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsSeriesAsync(deviceId, "weeks", startTime, endTime, code);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/months")]
        public async Task<IActionResult> GetStatisticsMonths(string deviceId, [FromQuery(Name = "start_time")] string startTime, [FromQuery(Name = "end_time")] string endTime, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsSeriesAsync(deviceId, "months", startTime, endTime, code);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/{deviceId}/statistics/diagnostics")]
        public async Task<IActionResult> GetStatisticsDiagnostics(string deviceId, [FromQuery(Name = "start_time")] string startTime, [FromQuery(Name = "end_time")] string endTime, [FromQuery] string code = "add_ele")
        {
            try
            {
                var result = await _tuya.GetStatisticsDiagnosticsAsync(deviceId, startTime, endTime, code);
                return Ok(result);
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

