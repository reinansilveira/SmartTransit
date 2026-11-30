using System.Globalization;
using SmartTransit.Domain.Common;

namespace SmartTransit.Application.Gtfs;

public sealed record GtfsStop(string Id, string? Code, string Name, double Latitude, double Longitude);

/// <param name="StopIds">Itinerário da viagem mais completa do sentido de ida (direction_id = 0).</param>
public sealed record GtfsRoute(string Id, string Code, string Name, string? Color, IReadOnlyList<string> StopIds);

public sealed record GtfsFeed(IReadOnlyList<GtfsStop> Stops, IReadOnlyList<GtfsRoute> Routes, int SkippedRows);

/// <summary>
/// Converte stops.txt, routes.txt, trips.txt e stop_times.txt no modelo do SmartTransit.
/// Uma linha GTFS (route) tem várias viagens (trips); como o domínio guarda um itinerário por linha,
/// usa a viagem de ida com mais paradas.
/// </summary>
public static class GtfsFeedParser
{
    public static GtfsFeed Parse(GtfsFeedSource source)
    {
        var skipped = 0;

        var stops = new List<GtfsStop>();
        foreach (var row in ReadRequired(source, "stops.txt"))
        {
            // location_type 0 (ou vazio) = ponto de embarque. Estações, entradas etc. ficam de fora.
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

        // trip_id -> (route_id, sentido)
        var trips = new Dictionary<string, (string RouteId, string Direction)>();
        foreach (var row in ReadRequired(source, "trips.txt"))
        {
            if (row["trip_id"] is { } tripId && row["route_id"] is { } routeId)
                trips[tripId] = (routeId, row["direction_id"] ?? "0");
        }

        var tripStops = new Dictionary<string, List<(int Sequence, string StopId)>>();
        foreach (var row in ReadRequired(source, "stop_times.txt"))
        {
            if (row["trip_id"] is not { } tripId || row["stop_id"] is not { } stopId ||
                !int.TryParse(row["stop_sequence"], CultureInfo.InvariantCulture, out var sequence))
            {
                skipped++;
                continue;
            }

            if (!tripStops.TryGetValue(tripId, out var list))
                tripStops[tripId] = list = [];
            list.Add((sequence, stopId));
        }

        var patternByRoute = tripStops
            .Where(t => trips.ContainsKey(t.Key))
            .GroupBy(t => trips[t.Key].RouteId)
            .ToDictionary(
                g => g.Key,
                g => g.OrderBy(t => trips[t.Key].Direction == "0" ? 0 : 1)
                      .ThenByDescending(t => t.Value.Count)
                      .ThenBy(t => t.Key, StringComparer.Ordinal)
                      .First().Value
                      .OrderBy(s => s.Sequence)
                      .Select(s => s.StopId)
                      .ToList());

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
