using System.Collections.Concurrent;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Infrastructure.Tracking;

internal sealed class InMemoryLivePositionStore : ILivePositionStore
{
    private readonly ConcurrentDictionary<long, VehiclePosition> _positions = new();

    public Task<IReadOnlyList<VehiclePosition>> UpsertAsync(IReadOnlyCollection<VehiclePosition> positions,
        CancellationToken ct = default)
    {
        var accepted = new List<VehiclePosition>();
        foreach (var position in positions)
        {
            var stored = _positions.AddOrUpdate(position.VehicleId, position,
                (_, current) => position.RecordedAt > current.RecordedAt ? position : current);
            if (ReferenceEquals(stored, position))
                accepted.Add(position);
        }
        return Task.FromResult<IReadOnlyList<VehiclePosition>>(accepted);
    }

    public Task<VehiclePosition?> GetAsync(long vehicleId, CancellationToken ct = default) =>
        Task.FromResult(_positions.GetValueOrDefault(vehicleId));

    public Task<IReadOnlyList<VehiclePosition>> GetAllAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VehiclePosition>>(_positions.Values.ToList());

    public Task<IReadOnlyList<VehiclePosition>> GetByLineAsync(long lineId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VehiclePosition>>(_positions.Values.Where(p => p.LineId == lineId).ToList());

    public Task<IReadOnlyList<VehicleNearby>> GetNearbyAsync(GeoCoordinate center, double radiusMeters, int limit,
        CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VehicleNearby>>(_positions.Values
            .Select(p => new VehicleNearby(p, p.Location.DistanceTo(center)))
            .Where(n => n.DistanceMeters <= radiusMeters)
            .OrderBy(n => n.DistanceMeters)
            .Take(limit)
            .ToList());
}
