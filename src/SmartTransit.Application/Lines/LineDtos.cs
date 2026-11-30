using System.ComponentModel.DataAnnotations;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Stops;

namespace SmartTransit.Application.Lines;

public sealed record CreateLineRequest(
    [property: Required, StringLength(32)] string Code,
    [property: Required, StringLength(200)] string Name,
    [property: StringLength(7)] string? Color = null,
    IReadOnlyList<long>? StopIds = null);

public sealed record UpdateLineRequest(
    [property: Required, StringLength(32)] string Code,
    [property: Required, StringLength(200)] string Name,
    [property: StringLength(7)] string? Color = null);

public sealed record SetLineStopsRequest([property: Required] IReadOnlyList<long> StopIds);

/// <param name="Position">Posição (1 = início). Sem valor, a parada vai para o final.</param>
public sealed record AddLineStopRequest([property: Range(1, long.MaxValue)] long StopId, [property: Range(1, 10_000)] int? Position = null);

public sealed record LineSummaryResponse(long Id, string Code, string Name, string? Color, int StopCount)
{
    public static LineSummaryResponse From(Line line) => new(line.Id, line.Code, line.Name, line.Color, line.Stops.Count);
}

public sealed record LineStopResponse(int Sequence, long StopId, string Name, double Latitude, double Longitude);

public sealed record LineResponse(long Id, string Code, string Name, string? Color, IReadOnlyList<LineStopResponse> Stops)
{
    public static LineResponse From(Line line, IReadOnlyDictionary<long, Stop> stops) => new(
        line.Id, line.Code, line.Name, line.Color,
        line.Stops
            .Where(ls => stops.ContainsKey(ls.StopId))
            .Select(ls =>
            {
                var stop = stops[ls.StopId];
                return new LineStopResponse(ls.Sequence, stop.Id, stop.Name, stop.Latitude, stop.Longitude);
            })
            .ToList());
}
