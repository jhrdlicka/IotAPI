using iot.Models;
using iot.Repository;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace iot.Services.Workflow
{
    public class WorkflowService
    {
        private readonly Iiot_workflowRepository _workflowRepository;
        private readonly Iiot_workflowRunRepository _runRepository;
        private readonly Iiot_workflowStateRepository _stateRepository;
        private readonly Iiot_deviceRepository _deviceRepository;
        private readonly Iiot_sampleRepository _sampleRepository;
        private readonly Iiot_taskRepository _taskRepository;
        private readonly ILogger<WorkflowService> _logger;

        public WorkflowService(
            Iiot_workflowRepository workflowRepository,
            Iiot_workflowRunRepository runRepository,
            Iiot_workflowStateRepository stateRepository,
            Iiot_deviceRepository deviceRepository,
            Iiot_sampleRepository sampleRepository,
            Iiot_taskRepository taskRepository,
            ILogger<WorkflowService> logger)
        {
            _workflowRepository = workflowRepository;
            _runRepository = runRepository;
            _stateRepository = stateRepository;
            _deviceRepository = deviceRepository;
            _sampleRepository = sampleRepository;
            _taskRepository = taskRepository;
            _logger = logger;
        }

        public Task<List<iot_workflow>> GetAllAsync()
            => _workflowRepository.Getiot_workflow();

        public Task<iot_workflow> GetAsync(long id)
            => _workflowRepository.Getiot_workflow(id);

        public Task<List<iot_workflow_run>> GetRunsAsync(long workflowId, int take = 50)
            => _runRepository.Getiot_workflow_run(workflowId, Math.Min(Math.Max(take, 1), 200));

        public Task<List<iot_workflow_state>> GetStateAsync(long workflowId)
            => _stateRepository.Getiot_workflow_state(workflowId);

        public async Task<iot_workflow> CreateAsync(WorkflowUpsertRequest request)
        {
            var now = DateTime.UtcNow;
            var workflow = new iot_workflow();
            ApplyRequest(workflow, request, now, isCreate: true);
            return await _workflowRepository.Postiot_workflow(workflow);
        }

        public async Task<iot_workflow> UpdateAsync(long id, WorkflowUpsertRequest request)
        {
            var workflow = await _workflowRepository.Getiot_workflow(id);
            if (workflow == null)
                return null;

            ApplyRequest(workflow, request, DateTime.UtcNow, isCreate: false);
            return await _workflowRepository.Putiot_workflow(id, workflow);
        }

        public async Task<bool> SetEnabledAsync(long id, bool enabled)
        {
            return await _workflowRepository.Putiot_workflow_enabled(id, enabled) != null;
        }

        public Task<bool> DeleteAsync(long id)
        {
            return _workflowRepository.Deleteiot_workflow(id);
        }

        public async Task<WorkflowEvaluation> EvaluateAsync(long workflowId, bool dryRun)
        {
            var workflow = await _workflowRepository.Getiot_workflow(workflowId);
            if (workflow == null)
                throw new KeyNotFoundException("Workflow was not found.");

            return (await RunAsync(workflow, dryRun)).Evaluation;
        }

        public async Task ExecuteDueWorkflowsAsync(DateTime utcNow)
        {
            var candidates = await _workflowRepository.Putiot_workflow_lockdue(utcNow, 25);

            foreach (var workflow in candidates)
            {
                try
                {
                    await RunAsync(workflow, dryRun: false);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Workflow {WorkflowId} execution failed", workflow.id);
                    workflow.next_run_at = utcNow.AddSeconds(Math.Max(5, workflow.intervalseconds));
                }
                finally
                {
                    workflow.locked_until = null;
                    await _workflowRepository.Putiot_workflow_unlock(workflow);
                }
            }
        }

        private async Task<RunResult> RunAsync(iot_workflow workflow, bool dryRun)
        {
            var definition = ParseAndValidate(workflow.definitionjson);
            var states = await _stateRepository.Getiot_workflow_state(workflow.id);

            var aggregateState = states.FirstOrDefault(x => x.node_key == "__workflow");
            var previousResult = aggregateState?.last_result;
            var evaluation = await EvaluateDefinitionAsync(definition, states, DateTime.UtcNow, workflow.timezone);

            var actionAllowed = ShouldExecuteActions(definition, previousResult, evaluation.Result, aggregateState?.last_action_at, evaluation.EvaluatedAtUtc);
            evaluation.WouldCreateAction = actionAllowed;

            if (dryRun)
                return new RunResult { Evaluation = evaluation, CreatedTaskId = null };

            var run = new iot_workflow_run
            {
                workflowid = workflow.id,
                started_at = evaluation.EvaluatedAtUtc,
                status = "RUNNING"
            };
            await _runRepository.Postiot_workflow_run(run);

            long? createdTaskId = null;
            try
            {
                foreach (var condition in evaluation.Conditions)
                    await UpsertConditionStateAsync(workflow.id, condition, states, evaluation.EvaluatedAtUtc);

                aggregateState = states.FirstOrDefault(x => x.node_key == "__workflow");
                if (aggregateState == null)
                {
                    aggregateState = new iot_workflow_state
                    {
                        workflowid = workflow.id,
                        node_key = "__workflow"
                    };
                    states.Add(aggregateState);
                    await _stateRepository.Postiot_workflow_state(aggregateState);
                }

                aggregateState.last_result = evaluation.Result;
                aggregateState.updated_at = evaluation.EvaluatedAtUtc;
                if (evaluation.Result == true && previousResult != true)
                    aggregateState.condition_since = evaluation.EvaluatedAtUtc;
                else if (evaluation.Result != true)
                    aggregateState.condition_since = null;

                if (actionAllowed)
                {
                    createdTaskId = await ExecuteActionsAsync(workflow, run, definition.Actions);
                    if (createdTaskId.HasValue)
                        aggregateState.last_action_at = evaluation.EvaluatedAtUtc;
                }

                run.condition_result = evaluation.Result;
                run.snapshot_json = evaluation.Snapshot.ToString(Formatting.None);
                run.created_task_id = createdTaskId;
                run.status = createdTaskId.HasValue ? "ACTION_CREATED" : evaluation.Result == true ? "NO_ACTION" : "EVALUATED";
                run.finished_at = DateTime.UtcNow;
                await _runRepository.Putiot_workflow_run(run.id, run);
                await _stateRepository.Putiot_workflow_state(aggregateState);
            }
            catch (Exception ex)
            {
                run.status = "FAILED";
                run.error_message = ex.Message;
                run.finished_at = DateTime.UtcNow;
                await _runRepository.Putiot_workflow_run(run.id, run);
                throw;
            }

            return new RunResult { Evaluation = evaluation, CreatedTaskId = createdTaskId };
        }

        private async Task<WorkflowEvaluation> EvaluateDefinitionAsync(WorkflowDefinition definition, List<iot_workflow_state> states, DateTime evaluatedAt, string defaultTimezone)
        {
            var evaluation = new WorkflowEvaluation { EvaluatedAtUtc = evaluatedAt };
            for (var index = 0; index < definition.Conditions.Count; index++)
            {
                var condition = definition.Conditions[index];
                var key = condition.Value<string>("key") ?? "condition-" + (index + 1);
                condition["key"] = key;
                if (string.Equals(condition.Value<string>("type"), "time_window", StringComparison.OrdinalIgnoreCase)
                    && condition["timezone"] == null)
                {
                    condition["timezone"] = defaultTimezone;
                }

                evaluation.Conditions.Add(await EvaluateConditionAsync(condition, states.FirstOrDefault(x => x.node_key == key), evaluatedAt));
            }

            if (definition.Operator.Equals("any", StringComparison.OrdinalIgnoreCase))
            {
                if (evaluation.Conditions.Any(x => x.Result == true))
                    evaluation.Result = true;
                else if (evaluation.Conditions.Any(x => x.Result == null))
                    evaluation.Result = null;
                else
                    evaluation.Result = false;
            }
            else
            {
                if (evaluation.Conditions.Any(x => x.Result == false))
                    evaluation.Result = false;
                else if (evaluation.Conditions.Any(x => x.Result == null))
                    evaluation.Result = null;
                else
                    evaluation.Result = evaluation.Conditions.Count > 0;
            }

            return evaluation;
        }

        private async Task<ConditionEvaluation> EvaluateConditionAsync(JObject condition, iot_workflow_state storedState, DateTime evaluatedAt)
        {
            var type = condition.Value<string>("type")?.Trim().ToLowerInvariant();
            var key = condition.Value<string>("key");

            switch (type)
            {
                case "sample_value":
                    return await EvaluateSampleValueAsync(condition, key, evaluatedAt);
                case "sample_duration":
                    return await EvaluateSampleDurationAsync(condition, key, storedState, evaluatedAt);
                case "sample_changed":
                    return await EvaluateSampleChangedAsync(condition, key, evaluatedAt);
                case "sample_aggregate":
                    return await EvaluateSampleAggregateAsync(condition, key, evaluatedAt);
                case "time_window":
                    return EvaluateTimeWindow(condition, key, evaluatedAt);
                default:
                    throw new ArgumentException("Unsupported condition type '" + type + "'.");
            }
        }

        private async Task<ConditionEvaluation> EvaluateSampleValueAsync(JObject condition, string key, DateTime evaluatedAt)
        {
            var sample = await GetLatestSampleAsync(condition.Value<string>("deviceCode"));
            var evaluation = CreateSampleEvaluation(key, "sample_value", sample);
            if (sample?.value == null)
            {
                evaluation.Result = null;
                evaluation.Reason = "No sample exists.";
                return evaluation;
            }

            if (IsStale(condition, sample, evaluatedAt))
            {
                evaluation.Result = null;
                evaluation.Reason = "Latest sample is stale.";
                return evaluation;
            }

            evaluation.Result = Compare(sample.value.Value, condition);
            evaluation.Reason = evaluation.Result == true ? "Comparison matched." : "Comparison did not match.";
            return evaluation;
        }

        private async Task<ConditionEvaluation> EvaluateSampleDurationAsync(JObject condition, string key, iot_workflow_state storedState, DateTime evaluatedAt)
        {
            var sample = await GetLatestSampleAsync(condition.Value<string>("deviceCode"));
            var evaluation = CreateSampleEvaluation(key, "sample_duration", sample);
            if (sample?.value == null || IsStale(condition, sample, evaluatedAt))
            {
                evaluation.Result = null;
                evaluation.Reason = "No fresh sample exists.";
                return evaluation;
            }

            var rawResult = Compare(sample.value.Value, condition);
            var durationSeconds = Math.Max(0, condition.Value<int?>("durationSeconds") ?? 0);
            DateTime? since = rawResult ? storedState?.condition_since : null;
            if (rawResult && !since.HasValue)
            {
                since = evaluatedAt;
                if (storedState != null && storedState.last_result == true && storedState.last_sample_at.HasValue)
                    since = storedState.last_sample_at.Value;
            }

            evaluation.Result = rawResult && (evaluatedAt - since.Value).TotalSeconds >= durationSeconds;
            evaluation.Reason = rawResult
                ? $"Condition has been true for {(evaluatedAt - since.Value).TotalSeconds:0} seconds (required {durationSeconds})."
                : "Comparison is currently false.";
            evaluation.State = new JObject
            {
                ["rawResult"] = rawResult,
                ["conditionSince"] = since.HasValue ? JToken.FromObject(since.Value) : null
            };
            return evaluation;
        }

        private async Task<ConditionEvaluation> EvaluateSampleChangedAsync(JObject condition, string key, DateTime evaluatedAt)
        {
            var device = await FindDeviceAsync(condition.Value<string>("deviceCode"));
            var samples = device == null
                ? new List<iot_sample>()
                : await _sampleRepository.Getiot_sample_latest(device.id, 2);

            var latest = samples.FirstOrDefault();
            var previous = samples.Skip(1).FirstOrDefault();
            var evaluation = CreateSampleEvaluation(key, "sample_changed", latest);
            if (latest == null || previous == null || IsStale(condition, latest, evaluatedAt))
            {
                evaluation.Result = null;
                evaluation.Reason = "At least two fresh samples are required.";
                return evaluation;
            }

            evaluation.PreviousValue = previous.value;
            var delta = latest.value.Value - previous.value.Value;
            var minimumDelta = Math.Abs(condition.Value<decimal?>("minimumDelta") ?? 0m);
            var direction = (condition.Value<string>("direction") ?? "any").ToLowerInvariant();
            evaluation.Result = direction == "rising" ? delta >= minimumDelta
                : direction == "falling" ? delta <= -minimumDelta
                : Math.Abs(delta) >= minimumDelta;
            evaluation.Reason = $"Latest delta is {delta.ToString(CultureInfo.InvariantCulture)} ({direction}).";
            return evaluation;
        }

        private async Task<ConditionEvaluation> EvaluateSampleAggregateAsync(JObject condition, string key, DateTime evaluatedAt)
        {
            var device = await FindDeviceAsync(condition.Value<string>("deviceCode"));
            if (device == null)
                return new ConditionEvaluation { Key = key, Type = "sample_aggregate", Result = null, Reason = "Device not found." };

            var since = evaluatedAt.AddSeconds(-Math.Max(1, condition.Value<int?>("windowSeconds") ?? 300));
            var values = await _sampleRepository.Getiot_sample_values(device.id, since, evaluatedAt);

            if (values.Count == 0)
                return new ConditionEvaluation { Key = key, Type = "sample_aggregate", Result = null, Reason = "No samples in window." };

            var aggregate = (condition.Value<string>("aggregate") ?? "average").ToLowerInvariant();
            decimal value = aggregate == "minimum" || aggregate == "min" ? values.Min()
                : aggregate == "maximum" || aggregate == "max" ? values.Max()
                : aggregate == "sum" ? values.Sum()
                : values.Average();

            return new ConditionEvaluation
            {
                Key = key,
                Type = "sample_aggregate",
                Value = value,
                Result = Compare(value, condition),
                Reason = $"{aggregate} from {values.Count} samples."
            };
        }

        private ConditionEvaluation EvaluateTimeWindow(JObject condition, string key, DateTime evaluatedAt)
        {
            TimeZoneInfo zone;
            try
            {
                zone = FindTimeZone(condition.Value<string>("timezone") ?? "UTC");
            }
            catch (Exception)
            {
                return new ConditionEvaluation { Key = key, Type = "time_window", Result = null, Reason = "Invalid timezone." };
            }

            var local = TimeZoneInfo.ConvertTimeFromUtc(evaluatedAt, zone);
            if (!TimeSpan.TryParse(condition.Value<string>("from"), CultureInfo.InvariantCulture, out var from)
                || !TimeSpan.TryParse(condition.Value<string>("to"), CultureInfo.InvariantCulture, out var to))
                return new ConditionEvaluation { Key = key, Type = "time_window", Result = null, Reason = "Invalid from/to time." };

            var current = local.TimeOfDay;
            var inside = from <= to ? current >= from && current <= to : current >= from || current <= to;
            var days = condition["days"]?.Values<string>().Select(x => x.ToLowerInvariant()).ToList();
            var dayName = local.DayOfWeek.ToString().ToLowerInvariant();
            var dayAllowed = days == null || days.Count == 0 || days.Contains(dayName);

            return new ConditionEvaluation
            {
                Key = key,
                Type = "time_window",
                Result = inside && dayAllowed,
                Reason = $"Local time {local:yyyy-MM-dd HH:mm:ss} in {zone.Id}."
            };
        }

        private async Task<long?> ExecuteActionsAsync(iot_workflow workflow, iot_workflow_run run, List<JObject> actions)
        {
            long? firstTaskId = null;
            foreach (var action in actions)
            {
                var type = action.Value<string>("type")?.Trim().ToLowerInvariant();
                if (type != "create_task")
                    throw new ArgumentException("Unsupported action type '" + type + "'.");

                var targetCode = action.Value<string>("targetDeviceCode");
                var command = action.Value<string>("command");
                var device = await FindDeviceAsync(targetCode);
                if (device == null)
                    throw new InvalidOperationException("Target device '" + targetCode + "' was not found.");

                if (await _taskRepository.Getiot_task_active(workflow.id, device.id, command))
                    continue;

                var task = new iot_task
                {
                    deviceid = device.id,
                    command = command,
                    taskstatusnm = "SCHEDULED",
                    scheduled = DateTime.UtcNow,
                    workflowid = workflow.id,
                    workflowrunid = run.id
                };
                await _taskRepository.Postiot_task(task);
                firstTaskId = firstTaskId ?? task.id;
            }

            return firstTaskId;
        }

        private async Task UpsertConditionStateAsync(long workflowId, ConditionEvaluation evaluation, List<iot_workflow_state> states, DateTime evaluatedAt)
        {
            var state = states.FirstOrDefault(x => x.node_key == evaluation.Key);
            var isNew = state == null;
            if (isNew)
            {
                state = new iot_workflow_state { workflowid = workflowId, node_key = evaluation.Key };
                states.Add(state);
            }

            var rawResult = evaluation.State?.Value<bool?>("rawResult") ?? evaluation.Result;
            state.last_result = rawResult;
            if (rawResult == true)
            {
                state.condition_since = evaluation.State?.Value<DateTime?>("conditionSince")
                    ?? state.condition_since
                    ?? evaluatedAt;
            }
            else
            {
                state.condition_since = null;
            }
            state.last_sample_id = evaluation.SampleId;
            state.last_sample_value = evaluation.Value;
            state.last_sample_at = evaluation.SampleTimestampUtc;
            state.state_json = evaluation.State?.ToString(Formatting.None);
            state.updated_at = evaluatedAt;

            if (isNew)
                await _stateRepository.Postiot_workflow_state(state);
            else
                await _stateRepository.Putiot_workflow_state(state);
        }

        private static bool ShouldExecuteActions(WorkflowDefinition definition, bool? previousResult, bool? result, DateTime? lastActionAt, DateTime now)
        {
            if (result != true)
                return false;

            var cooldown = Math.Max(0, definition.Trigger.CooldownSeconds);
            if (lastActionAt.HasValue && (now - lastActionAt.Value).TotalSeconds < cooldown)
                return false;

            var mode = (definition.Trigger.Mode ?? "on_transition").ToLowerInvariant();
            return mode == "while_true" || mode == "on_transition" && previousResult != true;
        }

        private static ConditionEvaluation CreateSampleEvaluation(string key, string type, iot_sample sample)
        {
            return new ConditionEvaluation
            {
                Key = key,
                Type = type,
                SampleId = sample?.id,
                Value = sample?.value,
                SampleTimestampUtc = sample?.timestamp
            };
        }

        private async Task<iot_sample> GetLatestSampleAsync(string deviceCode)
        {
            var device = await FindDeviceAsync(deviceCode);
            if (device == null)
                return null;

            return await _sampleRepository.Getiot_sample_latest(device.id);
        }

        private Task<iot_device> FindDeviceAsync(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
                return Task.FromResult<iot_device>(null);

            return GetDeviceByCodeAsync(code);
        }

        private async Task<iot_device> GetDeviceByCodeAsync(string code)
        {
            var result = await _deviceRepository.Getiot_device_getorcreatebycode(code, false);
            return result?.Value;
        }

        private static bool IsStale(JObject condition, iot_sample sample, DateTime evaluatedAt)
        {
            var maxAge = condition.Value<int?>("maxAgeSeconds");
            return maxAge.HasValue && (evaluatedAt - sample.timestamp).TotalSeconds > Math.Max(0, maxAge.Value);
        }

        private static bool Compare(decimal value, JObject condition)
        {
            var op = (condition.Value<string>("operator") ?? "equals").ToLowerInvariant();
            var expected = condition.Value<decimal?>("value");
            var min = condition.Value<decimal?>("min");
            var max = condition.Value<decimal?>("max");

            switch (op)
            {
                case "equals": return expected.HasValue && value == expected.Value;
                case "not_equals": return expected.HasValue && value != expected.Value;
                case "less_than": return expected.HasValue && value < expected.Value;
                case "less_than_or_equal": return expected.HasValue && value <= expected.Value;
                case "greater_than": return expected.HasValue && value > expected.Value;
                case "greater_than_or_equal": return expected.HasValue && value >= expected.Value;
                case "between": return min.HasValue && max.HasValue && value >= min.Value && value <= max.Value;
                case "outside": return min.HasValue && max.HasValue && (value < min.Value || value > max.Value);
                default: throw new ArgumentException("Unsupported comparison operator '" + op + "'.");
            }
        }

        private static TimeZoneInfo FindTimeZone(string id)
        {
            if (id.Equals("Europe/Prague", StringComparison.OrdinalIgnoreCase))
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Central Europe Standard Time"); }
            }

            return TimeZoneInfo.FindSystemTimeZoneById(id);
        }

        private static void ApplyRequest(iot_workflow workflow, WorkflowUpsertRequest request, DateTime now, bool isCreate)
        {
            if (request == null)
                throw new ArgumentException("Request body is required.");
            if (string.IsNullOrWhiteSpace(request.Name))
                throw new ArgumentException("Name is required.");
            if (request.IntervalSeconds < 5)
                throw new ArgumentException("IntervalSeconds must be at least 5 seconds.");
            if (request.Definition == null)
                throw new ArgumentException("Definition is required.");

            var definitionJson = request.Definition.ToString(Formatting.None);
            ParseAndValidate(definitionJson);

            workflow.name = request.Name.Trim();
            workflow.description = request.Description;
            workflow.enabled = request.Enabled;
            workflow.intervalseconds = request.IntervalSeconds;
            workflow.timezone = string.IsNullOrWhiteSpace(request.Timezone) ? "UTC" : request.Timezone.Trim();
            workflow.definitionjson = definitionJson;
            workflow.updated_at = now;
            if (isCreate)
            {
                workflow.created_at = now;
                workflow.next_run_at = now;
            }
            else if (workflow.next_run_at == DateTime.MinValue)
                workflow.next_run_at = now;
        }

        private static WorkflowDefinition ParseAndValidate(string json)
        {
            WorkflowDefinition definition;
            try
            {
                definition = JsonConvert.DeserializeObject<WorkflowDefinition>(json);
            }
            catch (JsonException ex)
            {
                throw new ArgumentException("Definition must be valid JSON.", ex);
            }

            if (definition?.Conditions == null || definition.Conditions.Count == 0)
                throw new ArgumentException("Definition must contain at least one condition.");
            if (definition.Actions == null || definition.Actions.Count == 0)
                throw new ArgumentException("Definition must contain at least one action.");
            if (!(definition.Operator ?? "all").Equals("all", StringComparison.OrdinalIgnoreCase)
                && !definition.Operator.Equals("any", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Definition operator must be 'all' or 'any'.");

            var triggerMode = (definition.Trigger.Mode ?? "on_transition").ToLowerInvariant();
            if (triggerMode != "on_transition" && triggerMode != "while_true")
                throw new ArgumentException("Trigger mode must be 'on_transition' or 'while_true'.");
            if (definition.Trigger.CooldownSeconds < 0)
                throw new ArgumentException("Trigger cooldownSeconds cannot be negative.");

            var supportedConditionTypes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "sample_value", "sample_duration", "sample_changed", "sample_aggregate", "time_window"
            };
            var supportedOperators = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "equals", "not_equals", "less_than", "less_than_or_equal", "greater_than",
                "greater_than_or_equal", "between", "outside"
            };
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var condition in definition.Conditions)
            {
                var key = condition?.Value<string>("key");
                var type = condition?.Value<string>("type");
                if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(type))
                    throw new ArgumentException("Each condition requires key and type.");
                if (!supportedConditionTypes.Contains(type))
                    throw new ArgumentException("Unsupported condition type '" + type + "'.");
                if (!keys.Add(key))
                    throw new ArgumentException("Condition keys must be unique: " + key);

                if (!type.Equals("time_window", StringComparison.OrdinalIgnoreCase)
                    && string.IsNullOrWhiteSpace(condition.Value<string>("deviceCode")))
                {
                    throw new ArgumentException("Condition '" + key + "' requires deviceCode.");
                }

                if (type.Equals("time_window", StringComparison.OrdinalIgnoreCase))
                {
                    if (string.IsNullOrWhiteSpace(condition.Value<string>("from"))
                        || string.IsNullOrWhiteSpace(condition.Value<string>("to")))
                    {
                        throw new ArgumentException("Time-window condition '" + key + "' requires from and to.");
                    }
                }
                else if (!type.Equals("sample_changed", StringComparison.OrdinalIgnoreCase))
                {
                    var op = condition.Value<string>("operator");
                    if (string.IsNullOrWhiteSpace(op) || !supportedOperators.Contains(op))
                        throw new ArgumentException("Condition '" + key + "' requires a supported operator.");
                }
            }

            foreach (var action in definition.Actions)
            {
                var type = action?.Value<string>("type");
                if (string.IsNullOrWhiteSpace(type) || !type.Equals("create_task", StringComparison.OrdinalIgnoreCase))
                    throw new ArgumentException("Only the 'create_task' action type is currently supported.");
                if (string.IsNullOrWhiteSpace(action.Value<string>("targetDeviceCode")) || string.IsNullOrWhiteSpace(action.Value<string>("command")))
                    throw new ArgumentException("create_task requires targetDeviceCode and command.");
            }

            return definition;
        }

        private class RunResult
        {
            public WorkflowEvaluation Evaluation { get; set; }
            public long? CreatedTaskId { get; set; }
        }
    }
}
