using System;
using System.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using iot.Models;
using ker.Models;
using ker.Hubs;
using Microsoft.AspNetCore.SignalR;
using Newtonsoft.Json;

namespace iot.Repository
{
    public class iot_sampleRepository : Iiot_sampleRepository
    {
        private readonly DBContext _dbContext;
        private readonly IHubContext<ServerUpdateHub> _hubContext;
        private readonly string _entity;
        private Iiot_calendardayRepository _iot_calendardayRepository;

        public iot_sampleRepository(DBContext dbContext, IHubContext<ServerUpdateHub> hubContext)
        {
            _dbContext = dbContext;
            _hubContext = hubContext;
            _entity = "iot_sample";
            _iot_calendardayRepository = new iot_calendardayRepository(_dbContext, _hubContext);
        }

        public async Task<ActionResult<IEnumerable<iot_sample>>> Getiot_sample()
        {
            String lToday = DateTime.UtcNow.ToString("yyyy-MM-dd");
            return await _dbContext.iot_sample.Where(d=>d.calendarday.date == lToday).ToListAsync();
        }

        public async Task<ActionResult<iot_sample>> Getiot_sample(long id)
        {
            var iot_sample = await _dbContext.iot_sample.FindAsync(id);

            return iot_sample;
        }

        public async Task<ActionResult<IEnumerable<iot_sample>>> Getiot_sample_devicecodedate(String code, String fromdate, String todate)
        {
            var samples = _dbContext.iot_sample
                    .Where(d => d.device.code == code)
                    .Where(d => string.Compare(d.calendarday.date, fromdate) >= 0)
                    .Where(d => string.Compare(d.calendarday.date, todate) <= 0);

            return await samples.ToListAsync();
        }

        public Task<iot_sample> Getiot_sample_latest(long deviceId)
            => _dbContext.iot_sample.AsNoTracking()
                .Where(x => x.deviceid == deviceId)
                .OrderByDescending(x => x.timestamp)
                .FirstOrDefaultAsync();

        public Task<List<iot_sample>> Getiot_sample_latest(long deviceId, int take)
            => _dbContext.iot_sample.AsNoTracking()
                .Where(x => x.deviceid == deviceId && x.value.HasValue)
                .OrderByDescending(x => x.timestamp)
                .Take(take)
                .ToListAsync();

        public Task<List<decimal>> Getiot_sample_values(long deviceId, DateTime since, DateTime until)
            => _dbContext.iot_sample.AsNoTracking()
                .Where(x => x.deviceid == deviceId && x.value.HasValue && x.timestamp >= since && x.timestamp <= until)
                .Select(x => x.value.Value)
                .ToListAsync();

        public async Task<IActionResult> Putiot_sample(long id, iot_sample iot_sample)
        {
            if (id != iot_sample.id)
            {
                throw new ArgumentException("Provided object does not fit the ID",
                                  nameof(id));
                //return BadRequest();
            }

            if (iot_sample.importance == null)
                iot_sample.importance = 0;

            if (iot_sample.timestamp == DateTime.MinValue)
                iot_sample.timestamp = DateTime.UtcNow;
            else
                iot_sample.timestamp = NormalizeTimestampToUtc(iot_sample.timestamp);

            _dbContext.Entry(iot_sample).State = EntityState.Modified;

            try
            {
                await _dbContext.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!iot_sampleExists(id))
                {
                    throw new InvalidOperationException("Record ("+_entity+") not found");
                    //return NotFound();
                }
                else
                {
                    throw;
                }
            }

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.UPDATE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            //return NoContent();
            return null;
        }

        public async Task<int> Calcimportancetodayall()
        {            
           String lToday = DateTime.UtcNow.ToString("yyyy-MM-dd");
           return await Calcimportanceall(lToday, lToday,999999);                
        }

        public async Task<int> Calcimportanceall(String fromdate, String todate, int maxtochange)
        {
            var devices = _dbContext.iot_device.ToList();
            int lChanged = 0;
            for (int i = 0; (i < devices.Count)&&(lChanged < maxtochange); i++)
            {
                // test if there are any noncalculated samples
                /*
                var sample = _dbContext.iot_sample
                    .Where(d => d.device.code == devices[i].code)
                    .Where(d => string.Compare(d.calendarday.date, fromdate) >= 0)
                    .Where(d => string.Compare(d.calendarday.date, todate) <= 0)
                    .Where(d => d.importance==null)
                    .FirstOrDefault();
                */
                string sql = $"select TOP(1) s.* from iot_sample s, iot_calendarday c where s.calendardayid=c.id and s.deviceid="+devices[i].id.ToString()+" and c.[date]>='"+fromdate+ "' and c.[date]<='" + fromdate + "' and s.importance is null";
                var samples = _dbContext.iot_sample.FromSqlRaw(sql).ToList();

                Thread.Sleep(30);

                if (samples.Count>0)
                {
                    var lLastChanged = await Calcimportance(devices[i].code, fromdate, todate, maxtochange - lChanged);
                    lChanged = lChanged + lLastChanged;
                }
            }
            return lChanged;
        }

        public async Task<int> Calcimportanceoldest(int maxtochange)
        {
            string sql = $"select * from iot_calendarday where [date] in (select min(mindate) from(select b.date mindate from iot_sample a, iot_calendarday b where a.importance is null and a.calendardayid = b.id group by b.date, a.deviceid having count(1) > 20) x)";
            var oldestcalendarday = _dbContext.iot_calendarday.FromSqlRaw(sql).ToList();
            int lChanged = 0;           
            for (int i = 0; ((i < oldestcalendarday.Count)&&(i<1)); i++)
            {
                var lLastChanged = await Calcimportanceall(oldestcalendarday[i].date, oldestcalendarday[i].date, maxtochange);
                lChanged =lChanged+lLastChanged;
            }
            return lChanged;
        }

        public async Task<int> Calcimportance(String code, String fromdate, String todate, int maxtochange)
        {
            const int MAXIMPORTANCE = 9;
            const int MINIMPORTANCE = 1;
            int lChanged = 0;

            var samples = _dbContext.iot_sample
                .Where(d => d.device.code == code)
                .Where(d => string.Compare(d.calendarday.date, fromdate) >= 0)
                .Where(d => string.Compare(d.calendarday.date, todate) <= 0)
                .OrderBy(d => d.timestamp)
                .ToList();

            if (samples.Count == 0)
                return 0;

            var targetImportance = Enumerable.Repeat(MINIMPORTANCE, samples.Count).ToArray();

            // Keep first and last sample always.
            targetImportance[0] = MAXIMPORTANCE;
            targetImportance[samples.Count - 1] = MAXIMPORTANCE;

            // (1) Preserve min/max in each hour + hour boundaries.
            var hourGroups = samples
                .Select((s, i) => new
                {
                    Sample = s,
                    Index = i,
                    Hour = new DateTime(s.timestamp.Year, s.timestamp.Month, s.timestamp.Day, s.timestamp.Hour, 0, 0, s.timestamp.Kind)
                })
                .GroupBy(x => x.Hour);

            foreach (var group in hourGroups)
            {
                var groupList = group.ToList();
                if (groupList.Count == 0)
                    continue;

                var firstIndex = groupList.First().Index;
                var lastIndex = groupList.Last().Index;
                targetImportance[firstIndex] = Math.Max(targetImportance[firstIndex], 7);
                targetImportance[lastIndex] = Math.Max(targetImportance[lastIndex], 7);

                var minItem = groupList.OrderBy(x => x.Sample.value ?? 0m).First();
                var maxItem = groupList.OrderByDescending(x => x.Sample.value ?? 0m).First();
                targetImportance[minItem.Index] = MAXIMPORTANCE;
                targetImportance[maxItem.Index] = MAXIMPORTANCE;
            }

            // (2) For discrete 0/1 values, keep exact transition timestamps.
            for (int i = 1; i < samples.Count; i++)
            {
                var prev = samples[i - 1].value;
                var curr = samples[i].value;

                if (IsBinaryValue(prev) && IsBinaryValue(curr) && prev != curr)
                {
                    targetImportance[i - 1] = MAXIMPORTANCE;
                    targetImportance[i] = MAXIMPORTANCE;
                }
            }

            // (3) Preserve curve shape using local interpolation error and slope change.
            for (int i = 1; i < samples.Count - 1; i++)
            {
                if (targetImportance[i] >= MAXIMPORTANCE)
                    continue;

                var prev = samples[i - 1];
                var curr = samples[i];
                var next = samples[i + 1];

                var dt1 = (curr.timestamp - prev.timestamp).TotalSeconds;
                var dt2 = (next.timestamp - curr.timestamp).TotalSeconds;

                if (dt1 <= 0 || dt2 <= 0)
                {
                    targetImportance[i] = Math.Max(targetImportance[i], 8);
                    continue;
                }

                var v0 = (double)(prev.value ?? 0m);
                var v1 = (double)(curr.value ?? 0m);
                var v2 = (double)(next.value ?? 0m);

                var ratio = dt1 / (dt1 + dt2);
                var predicted = v0 + ((v2 - v0) * ratio);
                var error = Math.Abs(v1 - predicted);

                var norm = Math.Max(0.000001, Math.Max(Math.Abs(v2 - v0), Math.Max(Math.Abs(v1), Math.Abs(predicted))));
                var relativeError = error / norm;

                var slope1 = (v1 - v0) / dt1;
                var slope2 = (v2 - v1) / dt2;
                var slopeChange = Math.Abs(slope2 - slope1);

                var score = (relativeError * 8.0) + Math.Min(slopeChange * 60.0, 4.0);
                var curveImportance = MapCurveScoreToImportance(score);

                // In sparse areas keep slightly more points.
                var minGapSeconds = Math.Min(dt1, dt2);
                if (minGapSeconds > 1800) // 30+ min around the sample
                    curveImportance = Math.Max(curveImportance, 6);

                targetImportance[i] = Math.Max(targetImportance[i], curveImportance);
            }

            // Apply computed importances.
            for (int i = 0; (i < samples.Count) && (lChanged < maxtochange); i++)
            {
                var newImportance = Math.Max(MINIMPORTANCE, Math.Min(MAXIMPORTANCE, targetImportance[i]));
                if ((samples[i].importance ?? 0) == newImportance)
                    continue;

                samples[i].importance = newImportance;
                await Putiot_sample(samples[i].id, samples[i]);
                lChanged++;
            }

            return lChanged;
        }

        private static bool IsBinaryValue(decimal? value)
        {
            if (!value.HasValue)
                return false;

            return value.Value == 0m || value.Value == 1m;
        }

        private static int MapCurveScoreToImportance(double score)
        {
            if (score >= 4.0) return 8;
            if (score >= 2.5) return 7;
            if (score >= 1.5) return 6;
            if (score >= 0.9) return 5;
            if (score >= 0.5) return 4;
            if (score >= 0.25) return 3;
            if (score >= 0.12) return 2;
            return 1;
        }


        public async Task<ActionResult<iot_sample>> Postiot_sample(iot_sample iot_sample)
        {
            // if timestamp is not provided, default it to Now
            if (iot_sample.timestamp == DateTime.MinValue)
                iot_sample.timestamp = DateTime.UtcNow;
            else
                iot_sample.timestamp = NormalizeTimestampToUtc(iot_sample.timestamp);

            // calculate or validate calendarday
            String lTimestampDay = iot_sample.timestamp.ToString("yyyy-MM-dd");

            var iot_calendarday = await _iot_calendardayRepository.Getiot_calendarday_getorcreatebydate(lTimestampDay);

            if (iot_calendarday == null)
                throw new InvalidOperationException("Calendar day creation failed");
            if (iot_sample.calendardayid == null)
                iot_sample.calendardayid = iot_calendarday.id;
            else
                if (iot_sample.calendardayid != iot_calendarday.id)
                    throw new ArgumentException("Provided calendardayid does not fit the timestamp ("+ lTimestampDay + ")", nameof(iot_calendarday.id));


            _dbContext.iot_sample.Add(iot_sample);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.INSERT, iot_sample.id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            //return CreatedAtAction("Postiot_sample", new { id = iot_sample.id }, iot_sample);
            return iot_sample;
        }


        private static DateTime NormalizeTimestampToUtc(DateTime timestamp)
        {
            if (timestamp.Kind == DateTimeKind.Utc)
                return DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);

            if (timestamp.Kind == DateTimeKind.Local)
                return timestamp.ToUniversalTime();

            return DateTime.SpecifyKind(timestamp, DateTimeKind.Utc);
        }

        public async Task<ActionResult<iot_sample>> Deleteiot_sample(long id)
        {
            var iot_sample = await _dbContext.iot_sample.FindAsync(id);
            if (iot_sample == null)
            {
                throw new InvalidOperationException("Record (" + _entity + ") not found");
                //return NotFound();
            }

            _dbContext.iot_sample.Remove(iot_sample);
            await _dbContext.SaveChangesAsync();

            var lMsg = new ServerUpdateHubMsg(_entity, ServerUpdateHubMsg.TOperation.DELETE, id);
            var lJson = JsonConvert.SerializeObject(lMsg);
            await _hubContext.Clients.All.SendAsync(lMsg.entity, lJson);

            return iot_sample;
        }

        public bool iot_sampleExists(long id)
        {
            return _dbContext.iot_sample.Any(e => e.id == id);
        }
    }
}