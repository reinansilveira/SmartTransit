using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Tracking;

namespace SmartTransit.Infrastructure.Tracking;

internal sealed class HistoryRetentionService(
    IServiceScopeFactory scopeFactory,
    IOptions<TrackingOptions> options,
    TimeProvider clock,
    ILogger<HistoryRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var cutoff = clock.GetUtcNow() - options.Value.HistoryRetention;
                var deleted = await scope.ServiceProvider.GetRequiredService<IPositionHistory>()
                    .DeleteOlderThanAsync(cutoff, stoppingToken);
                if (deleted > 0)
                    logger.LogInformation("{Count} posições anteriores a {Cutoff:u} removidas do histórico", deleted, cutoff);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Falha ao limpar o histórico de posições");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
