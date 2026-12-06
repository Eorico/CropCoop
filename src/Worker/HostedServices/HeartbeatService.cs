using Microsoft.Extensions.Options;
using Worker.Configuration;

namespace Worker.HostedServices;

// Phase 1 placeholder job: proves the worker host starts, reads config and runs
// on a schedule. Later phases add Jobs/ that call Application use cases.
public sealed class HeartbeatService : BackgroundService
{
    private readonly ILogger<HeartbeatService> _logger;
    private readonly TimeSpan _interval;

    public HeartbeatService(ILogger<HeartbeatService> logger, IOptions<WorkerOptions> options)
    {
        _logger = logger;
        _interval = TimeSpan.FromSeconds(Math.Max(1, options.Value.HeartbeatSeconds));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Worker started; heartbeat every {Interval}", _interval);

        using var timer = new PeriodicTimer(_interval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
            _logger.LogInformation("Worker heartbeat at {UtcNow:O}", DateTime.UtcNow);
    }
}
