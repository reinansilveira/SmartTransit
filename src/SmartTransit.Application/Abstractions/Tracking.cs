using System.Threading.Channels;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Application.Abstractions;

/// <summary>Histórico de posições (append-only, alto volume).</summary>
public interface IPositionHistory
{
    Task AppendAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default);

    Task<IReadOnlyList<VehiclePosition>> GetAsync(long vehicleId, DateTimeOffset from, DateTimeOffset to, int limit,
        CancellationToken ct = default);

    /// <summary>Velocidade média dos veículos da linha em movimento desde <paramref name="since"/>.</summary>
    Task<double?> GetAverageSpeedKmhAsync(long lineId, DateTimeOffset since, CancellationToken ct = default);
}

public sealed record VehicleNearby(VehiclePosition Position, double DistanceMeters);

/// <summary>Última posição conhecida de cada veículo (Redis em produção).</summary>
public interface ILivePositionStore
{
    /// <summary>Grava só as posições mais novas que as já guardadas e devolve as que foram aceitas.</summary>
    Task<IReadOnlyList<VehiclePosition>> UpsertAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default);

    Task<VehiclePosition?> GetAsync(long vehicleId, CancellationToken ct = default);
    Task<IReadOnlyList<VehiclePosition>> GetByLineAsync(long lineId, CancellationToken ct = default);
    Task<IReadOnlyList<VehicleNearby>> GetNearbyAsync(GeoCoordinate center, double radiusMeters, int limit, CancellationToken ct = default);
}

public interface IPositionBroadcaster
{
    Task BroadcastAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default);
}

public interface IPositionQueue
{
    bool TryEnqueue(VehiclePosition position);
    ChannelReader<VehiclePosition> Reader { get; }
    int Count { get; }
    void Complete();
}

public sealed record VehicleInfo(long Id, string Prefix, long? LineId);

/// <summary>Consulta de veículos com cache, usada no caminho quente da ingestão.</summary>
public interface IVehicleDirectory
{
    Task<VehicleInfo?> FindAsync(long vehicleId, CancellationToken ct = default);
    void Invalidate(long vehicleId);
}
