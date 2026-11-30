using System.Globalization;
using SmartTransit.Domain.Common;

namespace SmartTransit.Application.Gtfs;

public sealed record GtfsStop(string Id, string? Code, string Name, double Latitude, double Longitude);

public sealed record GtfsRoute(string Id, string Code, string Name, string? Color, IReadOnlyList<string> StopIds);

public sealed record GtfsFeed(IReadOnlyList<GtfsStop> Stops, IReadOnlyList<GtfsRoute> Routes, int SkippedRows);

public static class GtfsFeedParser
{
    public static GtfsFeed Parse(GtfsFeedSource source)
    {
        var skipped = 0;

        var stops = new List<GtfsStop>();
        foreach (var row in ReadRequired(source, "stops.txt"))
        {
            if (row["location_type"] is { } type && type != "0")
                continue;

            if (row["stop_id"] is not { } id || row["stop_name"] is not { } name ||
                !TryParse(row["stop_lat"], out var lat) || !TryParse(row["stop_lon"], out var lon) ||
                lat is < -90 or > 90 || lon is < -180 or > 180)
            {
                skipped++;
                continue;
            }

            stops.Add(new GtfsStop(id, row["stop_code"], name, lat, lon));
        }

        var routeRows = ReadRequired(source, "routes.txt").ToList();

        var trips = new Dictionary<string, (string RouteId, string Direction)>();
        foreach (var row in ReadRequired(source, "trips.txt"))
        {
            if (row["trip_id"] is { } tripId && row["route_id"] is { } routeId)
                trips[tripId] = (routeId, row["direction_id"] ?? "0");
        }

        var stopCountByTrip = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in ReadRequired(source, "stop_times.txt"))
        {
            if (row["trip_id"] is not { } tripId || row["stop_id"] is null ||
                !int.TryParse(row["stop_sequence"], CultureInfo.InvariantCulture, out _))
            {
                skipped++;
                continue;
            }

            stopCountByTrip[tripId] = stopCountByTrip.GetValueOrDefault(tripId) + 1;
        }

        var patternTripByRoute = stopCountByTrip
            .Where(t => trips.ContainsKey(t.Key))
            .GroupBy(t => trips[t.Key].RouteId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(t => trips[t.Key].Direction == "0" ? 0 : 1)
                      .ThenByDescending(t => t.Value)
                      .ThenBy(t => t.Key, StringComparer.Ordinal)
                      .First().Key);

        var patternTrips = patternTripByRoute.Values.ToHashSet(StringComparer.Ordinal);
        var patternStops = patternTrips.ToDictionary(t => t, _ => new List<(int Sequence, string StopId)>(), StringComparer.Ordinal);
        foreach (var row in ReadRequired(source, "stop_times.txt"))
        {
            if (row["trip_id"] is { } tripId && patternStops.TryGetValue(tripId, out var list) &&
                row["stop_id"] is { } stopId &&
                int.TryParse(row["stop_sequence"], CultureInfo.InvariantCulture, out var sequence))
            {
                list.Add((sequence, stopId));
            }
        }

        var patternByRoute = patternTripByRoute.ToDictionary(
            r => r.Key,
            r => patternStops[r.Value].OrderBy(s => s.Sequence).Select(s => s.StopId).ToList());

        var routes = new List<GtfsRoute>();
        foreach (var row in routeRows)
        {
            if (row["route_id"] is not { } id)
            {
                skipped++;
                continue;
            }

            var shortName = row["route_short_name"];
            var longName = row["route_long_name"];
            routes.Add(new GtfsRoute(
                id,
                shortName ?? longName ?? id,
                longName ?? shortName ?? id,
                row["route_color"],
                patternByRoute.GetValueOrDefault(id) ?? []));
        }

        return new GtfsFeed(stops, routes, skipped);
    }

    private static IEnumerable<GtfsRow> ReadRequired(GtfsFeedSource source, string fileName)
    {
        using var reader = source.Open(fileName) ?? throw new DomainException($"Arquivo obrigatório ausente no feed GTFS: {fileName}");
        foreach (var row in GtfsCsvReader.Read(reader))
            yield return row;
    }

    private static bool TryParse(string? value, out double result) =>
        double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
}
