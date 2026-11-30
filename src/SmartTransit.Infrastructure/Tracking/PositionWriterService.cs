using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Tracking;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Infrastructure.Tracking;

/// <summary>
/// Consome a fila e grava em lotes: fecha o lote quando atinge <see cref="TrackingOptions.BatchSize"/>
/// ou quando passa <see cref="TrackingOptions.FlushInterval"/> desde a primeira posição.
/// No desligamento, esvazia a fila antes de sair.
/// </summary>
internal sealed class PositionWriterService(
    IPositionQueue queue,
    IServiceScopeFactory scopeFactory,
    IOptions<TrackingOptions> options,
    ILogger<PositionWriterService> logger) : BackgroundService
{
    private readonly TrackingOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // O loop não usa o stoppingToken: termina quando a fila é completada em StopAsync e esvaziada.
        var reader = queue.Reader;
        while (await reader.WaitToReadAsync(CancellationToken.None))
        {
            var batch = await CollectBatchAsync(reader);
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<PositionBatchProcessor>().ProcessAsync(batch, CancellationToken.None);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erro inesperado ao processar lote de {Count} posições", batch.Count);
            }
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Gravando {Count} posições pendentes antes de desligar", queue.Count);
        queue.Complete();
        await base.StopAsync(cancellationToken);
    }

    private async Task<List<VehiclePosition>> CollectBatchAsync(System.Threading.Channels.ChannelReader<VehiclePosition> reader)
    {
        var batch = new List<VehiclePosition>(_options.BatchSize);
        using var window = new CancellationTokenSource(_options.FlushInterval);

        while (batch.Count < _options.BatchSize)
        {
            while (batch.Count < _options.BatchSize && reader.TryRead(out var position))
                batch.Add(position);

            if (batch.Count >= _options.BatchSize)
                break;

            try
            {
                if (!await reader.WaitToReadAsync(window.Token))
                    break; // fila completada
            }
            catch (OperationCanceledException)
            {
                break; // janela de flush encerrada
            }
        }

        return batch;
    }
}
