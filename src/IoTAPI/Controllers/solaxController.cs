using System;
using System.Threading.Tasks;
using iot.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace iot.Controllers
{
    [EnableCors]
    [Authorize]
    [Route("api/solax")]
    [ApiController]
    public class solaxController : ControllerBase
    {
        const int BusinessTypePV = 1; // 1 for PV, 
        const int DeviceTypeInverter = 1; // 1 for inverter, 2 for battery
        const long PlantId = 1628417331580379145;

        private readonly SolaxService _solax;
        private readonly SolaxSamplerService _sampler;

        public solaxController(SolaxService solax, SolaxSamplerService sampler)
        {
            _solax = solax;
            _sampler = sampler;
        }

        [AllowAnonymous]
        [HttpGet("plants")]
        public async Task<IActionResult> GetPlants([FromQuery] int? businessType, [FromQuery] long? plantId, [FromQuery] string plantName, [FromQuery] int? pageNo)
        {
            try
            {
                var payload = await _solax.GetPlantsAsync(businessType ?? BusinessTypePV, plantId ?? PlantId, plantName, pageNo);
                return Ok(WrapSuccess(payload));
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices")]
        public async Task<IActionResult> GetDevices([FromQuery] int? businessType, [FromQuery] int? deviceType, [FromQuery] long? plantId, [FromQuery] string deviceSn, [FromQuery] int? pageNo)
        {
            try
            {
                var payload = await _solax.GetDevicesAsync(businessType ?? BusinessTypePV, deviceType ?? DeviceTypeInverter, plantId ?? PlantId, deviceSn, pageNo);
                return Ok(WrapSuccess(payload));
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("plants/realtime")]
        public async Task<IActionResult> GetPlantRealtime([FromQuery] long? plantId, [FromQuery] int? businessType)
        {
            try
            {
                var payload = await _solax.GetPlantRealtimeAsync(plantId ?? PlantId, businessType ?? BusinessTypePV);
                return Ok(WrapSuccess(payload));
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("plants/statistics")]
        public async Task<IActionResult> GetPlantStatistics([FromQuery] long? plantId, [FromQuery] int? businessType, [FromQuery] int dateType, [FromQuery] string date)
        {
            try
            {
                var payload = await _solax.GetPlantStatisticsAsync(plantId ?? PlantId, businessType ?? BusinessTypePV, dateType, date);
                return Ok(WrapSuccess(payload));
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/realtime")]
        public async Task<IActionResult> GetDeviceRealtime([FromQuery] string snList, [FromQuery] int? deviceType, [FromQuery] int? businessType, [FromQuery] int? requestSnType)
        {
            try
            {
                var payload = await _solax.GetDeviceRealtimeAsync(snList, deviceType ?? DeviceTypeInverter, businessType ?? BusinessTypePV, requestSnType);
                return Ok(WrapSuccess(payload));
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        [AllowAnonymous]
        [HttpGet("devices/history")]
        public async Task<IActionResult> GetDeviceHistory(
            [FromQuery] string snList,
            [FromQuery] int? deviceType,
            [FromQuery] int? businessType,
            [FromQuery] long startTime,
            [FromQuery] long endTime,
            [FromQuery] int timeInterval,
            [FromQuery] int? requestSnType)
        {
            try
            {
                var payload = await _solax.GetDeviceHistoryAsync(snList, deviceType ?? DeviceTypeInverter, businessType ?? BusinessTypePV, startTime, endTime, timeInterval, requestSnType);
                return Ok(WrapSuccess(payload));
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
                return Ok(new
                {
                    success = result.success,
                    source = "solax",
                    data = result,
                    error = (object)null
                });
            }
            catch (Exception ex)
            {
                return HandleError(ex);
            }
        }

        private static object WrapSuccess(JObject payload)
        {
            return new
            {
                success = true,
                source = "solax",
                data = payload,
                error = (object)null
            };
        }

        private IActionResult HandleError(Exception ex)
        {
            if (ex is ArgumentException || ex is InvalidOperationException)
            {
                return BadRequest(new
                {
                    success = false,
                    source = "solax",
                    data = (object)null,
                    error = new
                    {
                        code = "VALIDATION_ERROR",
                        message = ex.Message
                    }
                });
            }

            if (ex is SolaxApiException sex)
            {
                return StatusCode(sex.StatusCode, new
                {
                    success = false,
                    source = "solax",
                    data = (object)null,
                    error = new
                    {
                        code = sex.Code ?? "SOLAX_UPSTREAM_ERROR",
                        message = sex.Message,
                        details = sex.Details == null ? null : JToken.FromObject(sex.Details)
                    }
                });
            }

            return StatusCode(502, new
            {
                success = false,
                source = "solax",
                data = (object)null,
                error = new
                {
                    code = "UPSTREAM_ERROR",
                    message = ex.Message
                }
            });
        }
    }
}
