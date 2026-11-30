using System.Threading.Channels;
using Microsoft.Extensions.Options;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Application.Tracking;

/// <summary>
/// Fila em memória entre a API e o gravador em lote. A requisição HTTP só valida e enfileira,
/// então a latência de escrita não depende do banco.
/// </summary>
public sealed class PositionQueue : IPositionQueue
{
    private readonly Channel<VehiclePosition> _channel;

    public PositionQueue(IOptions<TrackingOptions> options)
    {
        _channel = Channel.CreateBounded<VehiclePosition>(new BoundedChannelOptions(options.Value.QueueCapacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    public ChannelReader<VehiclePosition> Reader => _channel.Reader;

    public int Count => _channel.Reader.Count;

    public bool TryEnqueue(VehiclePosition position) => _channel.Writer.TryWrite(position);

    public void Complete() => _channel.Writer.TryComplete();
}
