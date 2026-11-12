namespace PROG7312_PART1_ST10443021.Services;

/// <summary>
/// Background consumer that continuously drains the FIFO telemetry queue and
/// runs the heartbeat sweep without requiring the operator to click Process next.
/// This bounded-FIFO/consumer design was positively assessed in Part 2 and is retained. It is a hosted service, the
/// framework's supported way to run long-lived background work inside an
/// ASP.NET Core app (Microsoft, 2026n).
///
/// The loop wakes every 50ms and processes up to
/// <see cref="ConsumerControl.BatchSize"/> packets per wake-up, so a burst of
/// traffic is absorbed without monopolising a CPU core. Pausing the consumer
/// (POST /api/telemetry/queue/pause) lets the FIFO backlog be demonstrated.
/// </summary>
public sealed class TelemetryConsumerService(
    TelemetryPipeline pipeline,
    ConsumerControl control,
    DeviceRegistryService registry,
    IConfiguration configuration,
    ILogger<TelemetryConsumerService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // 0 disables the heartbeat sweep. Default 120s so seeded demo devices do not flip to Disconnected mid-demo.
        int timeoutSeconds = configuration.GetValue<int>("Smartx:HeartbeatTimeoutSeconds", 120);
        var lastSweep = DateTime.UtcNow;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!control.Paused)
                    pipeline.Drain(control.BatchSize);

                if (timeoutSeconds > 0 && DateTime.UtcNow - lastSweep > TimeSpan.FromSeconds(5))
                {
                    lastSweep = DateTime.UtcNow;
                    var dropped = registry.SweepStale(TimeSpan.FromSeconds(timeoutSeconds));
                    foreach (var mac in dropped)
                        logger.LogWarning("Node {Mac} missed its heartbeat and was flagged as disconnected.", mac);
                }

                await Task.Delay(50, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Telemetry consumer iteration failed; continuing.");
                await Task.Delay(500, CancellationToken.None);
            }
        }
    }
}
