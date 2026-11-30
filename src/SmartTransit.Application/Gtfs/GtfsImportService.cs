using Microsoft.Extensions.Logging;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Common;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Stops;

namespace SmartTransit.Application.Gtfs;

public sealed record GtfsImportResult(
    int StopsCreated,
    int StopsUpdated,
    int LinesCreated,
    int LinesUpdated,
    int SkippedRows,
    TimeSpan Duration);

/// <summary>
/// Importa (ou reimporta) um feed GTFS. É idempotente: paradas e linhas são casadas pelo id do GTFS,
/// então rodar de novo com um feed atualizado só altera o que mudou.
/// </summary>
public sealed class GtfsImportService(
    IStopRepository stops,
    ILineRepository lines,
    IUnitOfWork unitOfWork,
    TimeProvider clock,
    ILogger<GtfsImportService> logger)
{
    private const int ChunkSize = 1_000;

    public async Task<GtfsImportResult> ImportAsync(GtfsFeedSource source, CancellationToken ct = default)
    {
        var started = clock.GetTimestamp();
        var feed = GtfsFeedParser.Parse(source);
        var skipped = feed.SkippedRows;
        int stopsCreated = 0, stopsUpdated = 0, linesCreated = 0, linesUpdated = 0;

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            var stopIdByGtfs = new Dictionary<string, Stop>(StringComparer.Ordinal);
            foreach (var chunk in feed.Stops.DistinctBy(s => s.Id).Chunk(ChunkSize))
            {
                var existing = (await stops.GetByGtfsIdsAsync(chunk.Select(s => s.Id).ToList(), token))
                    .ToDictionary(s => s.GtfsId!, StringComparer.Ordinal);

                foreach (var gtfsStop in chunk)
                {
                    try
                    {
                        var location = new GeoCoordinate(gtfsStop.Latitude, gtfsStop.Longitude);
                        if (existing.TryGetValue(gtfsStop.Id, out var stop))
                        {
                            stop.Update(gtfsStop.Name, location, gtfsStop.Code);
                            stopsUpdated++;
                        }
                        else
                        {
                            stop = new Stop(gtfsStop.Name, location, gtfsStop.Code, gtfsStop.Id);
                            stops.Add(stop);
                            stopsCreated++;
                        }
                        stopIdByGtfs[gtfsStop.Id] = stop;
                    }
                    catch (DomainException ex)
                    {
                        skipped++;
                        logger.LogWarning("Parada GTFS {GtfsId} ignorada: {Reason}", gtfsStop.Id, ex.Message);
                    }
                }

                await unitOfWork.SaveChangesAsync(token);
            }

            foreach (var chunk in feed.Routes.DistinctBy(r => r.Id).Chunk(ChunkSize))
            {
                var existing = (await lines.GetByGtfsIdsAsync(chunk.Select(r => r.Id).ToList(), token))
                    .ToDictionary(l => l.GtfsId!, StringComparer.Ordinal);

                foreach (var route in chunk)
                {
                    try
                    {
                        var stopIds = route.StopIds
                            .Where(stopIdByGtfs.ContainsKey)
                            .Select(id => stopIdByGtfs[id].Id)
                            .Distinct() // rotas circulares repetem a primeira parada no final
                            .ToList();

                        if (existing.TryGetValue(route.Id, out var line))
                        {
                            line.Update(route.Code, route.Name, route.Color);
                            linesUpdated++;
                        }
                        else
                        {
                            line = new Line(route.Code, route.Name, route.Color, route.Id);
                            lines.Add(line);
                            linesCreated++;
                        }
                        line.SetStops(stopIds);
                    }
                    catch (DomainException ex)
                    {
                        skipped++;
                        logger.LogWarning("Linha GTFS {GtfsId} ignorada: {Reason}", route.Id, ex.Message);
                    }
                }

                await unitOfWork.SaveChangesAsync(token);
            }
        }, ct);

        var result = new GtfsImportResult(stopsCreated, stopsUpdated, linesCreated, linesUpdated, skipped,
            clock.GetElapsedTime(started));
        logger.LogInformation("GTFS importado: {@Result}", result);
        return result;
    }
}
