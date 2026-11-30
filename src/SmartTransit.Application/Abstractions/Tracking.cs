using System.Threading.Channels;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Application.Abstractions;

public interface IPositionHistory
{
    Task AppendAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default);

    Task<IReadOnlyList<VehiclePosition>> GetAsync(long vehicleId, DateTimeOffset from, DateTimeOffset to, int limit,
        CancellationToken ct = default);

    Task<double?> GetAverageSpeedKmhAsync(long lineId, DateTimeOffset since, CancellationToken ct = default);

    Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default);
}

public sealed record VehicleNearby(VehiclePosition Position, double DistanceMeters);

public interface ILivePositionStore
{
    Task<IReadOnlyList<VehiclePosition>> UpsertAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default);

    Task<VehiclePosition?> GetAsync(long vehicleId, CancellationToken ct = default);
    Task<IReadOnlyList<VehiclePosition>> GetAllAsync(CancellationToken ct = default);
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

public sealed record RealtimeVehicleReading(
    string VehicleId,
    string? RouteId,
    double Latitude,
    double Longitude,
    double? SpeedKmh,
    double? Heading,
    DateTimeOffset RecordedAt);

public interface IRealtimeVehicleFeed
{
    Task<IReadOnlyList<RealtimeVehicleReading>> FetchAsync(CancellationToken ct = default);
}

public interface IVehicleDirectory
{
    Task<VehicleInfo?> FindAsync(long vehicleId, CancellationToken ct = default);
    void Invalidate(long vehicleId);
}
