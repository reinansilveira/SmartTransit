using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Tracking;

namespace SmartTransit.Infrastructure.Tracking.Realtime;

internal sealed class GtfsRealtimePoller(
    IServiceScopeFactory scopeFactory,
    IOptions<GtfsRealtimeOptions> options,
    TimeProvider clock,
    ILogger<GtfsRealtimePoller> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.PollInterval, clock);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var readings = await scope.ServiceProvider.GetRequiredService<IRealtimeVehicleFeed>().FetchAsync(stoppingToken);
                var result = await scope.ServiceProvider.GetRequiredService<RealtimeFeedIngestion>()
                    .IngestAsync(readings, stoppingToken);
                logger.LogInformation("GTFS-Realtime: {@Result}", result);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Falha ao ler o feed GTFS-Realtime");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
