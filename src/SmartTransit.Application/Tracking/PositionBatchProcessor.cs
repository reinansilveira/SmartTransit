using System.Diagnostics;
using Microsoft.Extensions.Logging;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Application.Tracking;

public sealed class PositionBatchProcessor(
    ILivePositionStore liveStore,
    IPositionBroadcaster broadcaster,
    IPositionHistory history,
    TrackingMetrics metrics,
    ILogger<PositionBatchProcessor> logger)
{
    public async Task ProcessAsync(IReadOnlyList<VehiclePosition> batch, CancellationToken ct = default)
    {
        if (batch.Count == 0)
            return;

        var started = Stopwatch.GetTimestamp();

        var latest = batch
            .GroupBy(p => p.VehicleId)
            .Select(g => g.MaxBy(p => p.RecordedAt)!)
            .ToList();

        try
        {
            var accepted = await liveStore.UpsertAsync(latest, ct);
            if (accepted.Count > 0)
                await broadcaster.BroadcastAsync(accepted, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Falha ao atualizar posições ao vivo de {Count} veículos", latest.Count);
        }

        try
        {
            await history.AppendAsync(batch, ct);
            metrics.Persisted.Add(batch.Count);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            metrics.Failed.Add(batch.Count);
            logger.LogError(ex, "Falha ao gravar {Count} posições no histórico", batch.Count);
        }

        metrics.BatchDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds);
    }
}
