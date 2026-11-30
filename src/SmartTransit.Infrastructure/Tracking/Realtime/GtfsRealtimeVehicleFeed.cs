using Microsoft.Extensions.Options;
using SmartTransit.Application.Abstractions;
using TransitRealtime;

namespace SmartTransit.Infrastructure.Tracking.Realtime;

internal sealed class GtfsRealtimeVehicleFeed(HttpClient http, IOptions<GtfsRealtimeOptions> options) : IRealtimeVehicleFeed
{
    public async Task<IReadOnlyList<RealtimeVehicleReading>> FetchAsync(CancellationToken ct = default)
    {
        var url = options.Value.VehiclePositionsUrl is { Length: > 0 } configured
            ? new Uri(configured)
            : throw new InvalidOperationException("GtfsRealtime:VehiclePositionsUrl não configurada.");

        await using var stream = await http.GetStreamAsync(url, ct);
        return Parse(FeedMessage.Parser.ParseFrom(stream));
    }

    internal static IReadOnlyList<RealtimeVehicleReading> Parse(FeedMessage feed)
    {
        var readings = new List<RealtimeVehicleReading>(feed.Entity.Count);
        foreach (var entity in feed.Entity)
        {
            if (entity.Vehicle is not { Position: { } position } vehicle)
                continue;

            var vehicleId = vehicle.Vehicle?.Id is { Length: > 0 } id ? id
                : vehicle.Vehicle?.Label is { Length: > 0 } label ? label
                : entity.Id;
            var timestamp = vehicle.HasTimestamp ? vehicle.Timestamp : feed.Header.Timestamp;
            if (string.IsNullOrEmpty(vehicleId) || timestamp == 0)
                continue;

            readings.Add(new RealtimeVehicleReading(
                vehicleId,
                vehicle.Trip?.RouteId is { Length: > 0 } routeId ? routeId : null,
                position.Latitude,
                position.Longitude,
                position.HasSpeed ? position.Speed * 3.6 : null,
                position.HasBearing ? position.Bearing : null,
                DateTimeOffset.FromUnixTimeSeconds((long)timestamp)));
        }
        return readings;
    }
}
