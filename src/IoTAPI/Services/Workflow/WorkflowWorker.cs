using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace iot.Services.Workflow
{
    public class WorkflowWorker : BackgroundService
    {
        private readonly IServiceProvider _services;
        private readonly ILogger<WorkflowWorker> _logger;
        private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

        public WorkflowWorker(IServiceProvider services, ILogger<WorkflowWorker> logger)
        {
            _services = services;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using (var scope = _services.CreateScope())
                    {
                        var workflowService = scope.ServiceProvider.GetRequiredService<WorkflowService>();
                        await workflowService.ExecuteDueWorkflowsAsync(DateTime.UtcNow);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Workflow worker cycle failed");
                }

                await Task.Delay(PollInterval, stoppingToken);
            }
        }
    }
}
