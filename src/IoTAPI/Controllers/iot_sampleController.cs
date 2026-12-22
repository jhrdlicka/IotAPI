using iot.Models;
using iot.Repository;
using iot.Services;
using ker.Hubs;
using ker.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace iot.Controllers
{
    [AllowAnonymous]
    //    [Authorize(Policy = "PCMUsersOnly")]
    [Authorize]
    [EnableCors]
    [Route("api/[controller]")]
    [ApiController]
    public class iot_sampleController : ControllerBase
    {
        private readonly Iiot_sampleRepository _iot_sampleRepository;
        private readonly IotSampleService _iotSampleService;

        public iot_sampleController(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext, IotSampleService iotSampleService)
        {
            _iot_sampleRepository = new iot_sampleRepository(dbContext, hubContext);
            _iotSampleService = iotSampleService;
        }

        // GET: api/iot_sample
        [HttpGet]
        public async Task<ActionResult<IEnumerable<iot_sample>>> Getiot_sample()
        {
            return await _iot_sampleRepository.Getiot_sample();
        }

        // GET: api/iot_sample/5
        [HttpGet("{id}")]
        public async Task<ActionResult<iot_sample>> Getiot_sample(long id)
        {
            return await _iot_sampleRepository.Getiot_sample(id);
        }

        // GET: api/iot_sample/devicecodedate/DEVICE01/2021-01-17/2199-12-31
        [HttpGet("devicecodedate/{code}/{fromdate}/{todate}")]
        public async Task<ActionResult<IEnumerable<iot_sample>>> Getiot_sample_devicecodedate(String code, String fromdate, String todate)
        {
            return await _iot_sampleRepository.Getiot_sample_devicecodedate(code, fromdate, todate);
        }

        // PUT: api/iot_sample/5
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPut("{id}")]
        public async Task<IActionResult> Putiot_sample(long id, iot_sample iot_sample)
        {
            return await _iot_sampleRepository.Putiot_sample(id, iot_sample);
        }

        // PUT: api/iot_sample/calcimportancetodayall
        [HttpPut("Calcimportancetodayall")]
        public async Task<IActionResult> Calcimportancetodayall()
        {
            return Ok(await _iot_sampleRepository.Calcimportancetodayall());
        }

        // PUT: api/iot_sample/calcimportanceall/2021-01-17/2199-12-31
        [HttpPut("calcimportanceall/{fromdate}/{todate}")]
        public async Task<IActionResult> Calcimportanceall(String fromdate, String todate)
        {
            return Ok(await _iot_sampleRepository.Calcimportanceall(fromdate, todate, 999999));
        }

        // PUT: api/iot_sample/calcimportanceoldest/200
        [HttpPut("calcimportanceoldest/{maxtochange}")]
        public async Task<IActionResult> Calcimportanceoldest(int maxtochange)
        {
            //var lChanged = await _iot_sampleRepository.Calcimportanceoldest();
            return Ok(await _iot_sampleRepository.Calcimportanceoldest(maxtochange));
        }

        // PUT: api/iot_sample/calcimportance/DEVICE01/2021-01-17/2199-12-31
        [HttpPut("calcimportance/{code}/{fromdate}/{todate}")]
        public async Task<IActionResult> Calcimportance(String code, String fromdate, String todate)
        {
            return Ok(await _iot_sampleRepository.Calcimportance(code, fromdate, todate, 999999));
        }


        // POST: api/iot_sample
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPost]
        public async Task<ActionResult<iot_sample>> Postiot_sample(iot_sample iot_sample)
        {
            return await _iot_sampleRepository.Postiot_sample(iot_sample);
        }


        // POST: api/iot_sample/devicecode/DEVICE01
        // To protect from overposting attacks, enable the specific properties you want to bind to, for
        // more details, see https://go.microsoft.com/fwlink/?linkid=2123754.
        [HttpPost("devicecode/{pDeviceCode}")]
        public async Task<ActionResult<iot_sample>> Postiot_sample_devicecode(string pDeviceCode, iot_sample iot_sample, bool pCreateIfNotExists = false)
        {
            return await _iotSampleService.SaveByDeviceCodeAsync(pDeviceCode, iot_sample, pCreateIfNotExists);
        }

        [HttpPost("batch")]
        [RequestSizeLimit(256 * 1024)]
        public async Task<IActionResult> Postiot_sample_batch([FromBody] IotSampleBatchRequest request)
        {
            try
            {
                var result = await _iotSampleService.SaveBatchAsync(request);
                return Ok(result);
            }
            catch (IotSampleBatchPayloadTooLargeException ex)
            {
                return StatusCode(413, new IotSampleBatchResponse
                {
                    Status = "error",
                    Error = new IotSampleBatchError
                    {
                        Code = "PAYLOAD_TOO_LARGE",
                        Message = ex.Message
                    }
                });
            }
            catch (ArgumentException ex)
            {
                return BadRequest(new IotSampleBatchResponse
                {
                    Status = "error",
                    Error = new IotSampleBatchError
                    {
                        Code = "VALIDATION_ERROR",
                        Message = ex.Message
                    }
                });
            }
            catch (Exception)
            {
                return StatusCode(500, new IotSampleBatchResponse
                {
                    Status = "error",
                    Error = new IotSampleBatchError
                    {
                        Code = "INTERNAL_ERROR",
                        Message = "An unexpected server error occurred."
                    }
                });
            }
        }


        // DELETE: api/iot_sample/5
        [HttpDelete("{id}")]
        public async Task<ActionResult<iot_sample>> Deleteiot_sample(long id)
        {
            return await _iot_sampleRepository.Deleteiot_sample(id);
        }

        private bool iot_sampleExists(long id)
        {
            return _iot_sampleRepository.iot_sampleExists(id);
        }
    }
}

