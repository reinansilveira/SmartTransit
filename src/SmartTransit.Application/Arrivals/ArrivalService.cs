using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Application.Tracking;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Stops;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Application.Arrivals;

/// <summary>Previsão de chegada (ETA) dos ônibus em uma parada.</summary>
public sealed class ArrivalService(
    IStopRepository stops,
    ILineRepository lines,
    IVehicleRepository vehicles,
    ILivePositionStore liveStore,
    IPositionHistory history,
    IMemoryCache cache,
    IOptions<TrackingOptions> options,
    TimeProvider clock)
{
    private static readonly TimeSpan AverageSpeedCacheDuration = TimeSpan.FromSeconds(30);

    private readonly TrackingOptions _options = options.Value;

    public async Task<StopArrivalsResponse> GetArrivalsAsync(long stopId, int limit, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var stop = await stops.GetByIdAsync(stopId, ct) ?? throw new NotFoundException("Parada", stopId);
        var servingLines = await lines.GetByStopIdAsync(stopId, ct);

        var routeStops = (await stops.GetByIdsAsync(
                servingLines.SelectMany(l => l.Stops).Select(s => s.StopId).Distinct().ToList(), ct))
            .ToDictionary(s => s.Id);

        var candidates = new List<(Line Line, VehiclePosition Position, EtaEstimate Eta)>();
        foreach (var line in servingLines)
        {
            var positions = (await liveStore.GetByLineAsync(line.Id, ct))
                .Where(p => p.LineId == line.Id && now - p.RecordedAt <= _options.LivePositionMaxAge)
                .ToList();
            if (positions.Count == 0)
                continue;

            var (route, targetIndex) = BuildRoute(line, stopId, routeStops);
            if (targetIndex < 0)
                continue;

            var averageSpeed = await GetAverageSpeedAsync(line.Id, now, ct);
            foreach (var position in positions)
            {
                // Sem média da linha, usa a velocidade do próprio veículo se ele estiver andando.
                var speed = averageSpeed ?? (position.SpeedKmh >= EtaCalculator.MinSpeedKmh ? position.SpeedKmh : null);
                var eta = EtaCalculator.Estimate(route, position.Location, targetIndex, speed);
                if (eta is not null)
                    candidates.Add((line, position, eta));
            }
        }

        var selected = candidates.OrderBy(c => c.Eta.TravelTime).Take(Math.Clamp(limit, 1, 50)).ToList();
        var prefixes = (await vehicles.GetByIdsAsync(selected.Select(c => c.Position.VehicleId).ToList(), ct))
            .ToDictionary(v => v.Id, v => v.Prefix);

        var arrivals = selected
            .Select(c => new ArrivalResponse(
                c.Position.VehicleId,
                prefixes.GetValueOrDefault(c.Position.VehicleId, "?"),
                c.Line.Id,
                c.Line.Code,
                c.Line.Name,
                c.Eta.StopsAway,
                c.Eta.DistanceMeters,
                (int)c.Eta.TravelTime.TotalSeconds,
                // A previsão parte do momento da leitura do GPS, não do momento da consulta.
                Max(c.Position.RecordedAt + c.Eta.TravelTime, now),
                c.Position.RecordedAt))
            .ToList();

        return new StopArrivalsResponse(stop.Id, stop.Name, now, arrivals);
    }

    private static (List<Domain.Geo.GeoCoordinate> Route, int TargetIndex) BuildRoute(Line line, long targetStopId,
        IReadOnlyDictionary<long, Stop> routeStops)
    {
        var route = new List<Domain.Geo.GeoCoordinate>();
        var targetIndex = -1;
        foreach (var lineStop in line.Stops)
        {
            if (!routeStops.TryGetValue(lineStop.StopId, out var stop))
                continue;
            if (lineStop.StopId == targetStopId)
                targetIndex = route.Count;
            route.Add(stop.Location);
        }
        return (route, targetIndex);
    }

    private Task<double?> GetAverageSpeedAsync(long lineId, DateTimeOffset now, CancellationToken ct) =>
        cache.GetOrCreateAsync($"avg-speed:{lineId}", entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = AverageSpeedCacheDuration;
            return history.GetAverageSpeedKmhAsync(lineId, now - _options.AverageSpeedWindow, ct);
        });

    private static DateTimeOffset Max(DateTimeOffset a, DateTimeOffset b) => a > b ? a : b;
}
