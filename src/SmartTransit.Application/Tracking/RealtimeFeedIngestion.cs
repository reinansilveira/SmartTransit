using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Common;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.Application.Tracking;

public sealed record RealtimeIngestResult(
    int Received,
    int Enqueued,
    int Unchanged,
    int Rejected,
    int VehiclesCreated,
    int WithoutLine);

public sealed class RealtimeFeedCheckpoint
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _lastRecordedAt = new(StringComparer.Ordinal);

    public bool IsNew(RealtimeVehicleReading reading) =>
        !_lastRecordedAt.TryGetValue(reading.VehicleId, out var last) || reading.RecordedAt > last;

    public void Mark(RealtimeVehicleReading reading) => _lastRecordedAt[reading.VehicleId] = reading.RecordedAt;
}

public sealed class RealtimeFeedIngestion(
    IVehicleRepository vehicles,
    ILineRepository lines,
    IVehicleDirectory directory,
    IPositionQueue queue,
    IUnitOfWork unitOfWork,
    RealtimeFeedCheckpoint checkpoint,
    TrackingMetrics metrics,
    IMemoryCache cache,
    TimeProvider clock)
{
    private static readonly TimeSpan RouteCacheDuration = TimeSpan.FromMinutes(5);

    public async Task<RealtimeIngestResult> IngestAsync(IReadOnlyList<RealtimeVehicleReading> readings,
        CancellationToken ct = default)
    {
        var latest = readings
            .Where(r => !string.IsNullOrWhiteSpace(r.VehicleId))
            .GroupBy(r => r.VehicleId, StringComparer.Ordinal)
            .Select(g => g.MaxBy(r => r.RecordedAt)!)
            .ToList();
        var fresh = latest.Where(checkpoint.IsNew).ToList();
        var unchanged = latest.Count - fresh.Count;

        if (fresh.Count == 0)
            return new RealtimeIngestResult(readings.Count, 0, unchanged, readings.Count - latest.Count, 0, 0);

        var rejected = readings.Count - latest.Count;
        var withoutFix = fresh.Where(r => r.Latitude == 0 && r.Longitude == 0).ToList();
        rejected += withoutFix.Count;
        fresh = fresh.Except(withoutFix).ToList();

        var routes = await GetRouteLookupAsync(ct);
        var known = (await vehicles.GetByExternalIdsAsync(fresh.Select(r => r.VehicleId).ToList(), ct))
            .ToDictionary(v => v.ExternalId!, StringComparer.Ordinal);
        var newPrefixes = fresh.Where(r => !known.ContainsKey(r.VehicleId))
            .Select(r => Vehicle.PrefixForExternalId(r.VehicleId)).Distinct().ToList();
        var takenPrefixes = new HashSet<string>(await vehicles.GetTakenPrefixesAsync(newPrefixes, ct));

        var created = 0;
        var withoutLine = 0;
        var reassigned = new List<Vehicle>();
        foreach (var reading in fresh.ToList())
        {
            long? lineId = reading.RouteId is not null && routes.TryGetValue(reading.RouteId, out var id) ? id : null;

            if (!known.TryGetValue(reading.VehicleId, out var vehicle))
            {
                if (!takenPrefixes.Add(Vehicle.PrefixForExternalId(reading.VehicleId)))
                {
                    fresh.Remove(reading);
                    rejected++;
                    continue;
                }

                vehicle = Vehicle.FromRealtimeFeed(reading.VehicleId, lineId);
                vehicles.Add(vehicle);
                known[reading.VehicleId] = vehicle;
                created++;
            }
            else if (lineId is not null && vehicle.LineId != lineId)
            {
                vehicle.AssignToLine(lineId);
                reassigned.Add(vehicle);
            }

            if (lineId is null)
                withoutLine++;
        }

        await unitOfWork.SaveChangesAsync(ct);
        foreach (var vehicle in reassigned)
            directory.Invalidate(vehicle.Id);

        var now = clock.GetUtcNow();
        var enqueued = 0;
        foreach (var reading in fresh)
        {
            var vehicle = known[reading.VehicleId];

            VehiclePosition position;
            try
            {
                position = VehiclePosition.Create(vehicle.Id, vehicle.LineId,
                    new GeoCoordinate(reading.Latitude, reading.Longitude),
                    Math.Clamp(reading.SpeedKmh ?? 0, 0, VehiclePosition.MaxSpeedKmh),
                    reading.Heading is >= 0 and < 360 ? reading.Heading : null,
                    reading.RecordedAt, now);
            }
            catch (DomainException)
            {
                rejected++;
                continue;
            }

            if (!queue.TryEnqueue(position))
            {
                rejected++;
                continue;
            }

            checkpoint.Mark(reading);
            enqueued++;
        }

        metrics.Received.Add(enqueued);
        metrics.Rejected.Add(rejected);
        return new RealtimeIngestResult(readings.Count, enqueued, unchanged, rejected, created, withoutLine);
    }

    private async Task<IReadOnlyDictionary<string, long>> GetRouteLookupAsync(CancellationToken ct) =>
        (await cache.GetOrCreateAsync("realtime-route-lookup", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = RouteCacheDuration;
            var keys = await lines.GetRouteKeysAsync(ct);

            var lookup = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            foreach (var group in keys.GroupBy(k => k.Code, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() == 1))
                lookup[group.Key] = group.Single().Id;
            foreach (var key in keys.Where(k => k.GtfsId is not null))
                lookup[key.GtfsId!] = key.Id;
            return lookup;
        }))!;
}
