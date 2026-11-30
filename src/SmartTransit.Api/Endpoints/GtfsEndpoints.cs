using SmartTransit.Api.Infrastructure;
using SmartTransit.Application.Gtfs;

namespace SmartTransit.Api.Endpoints;

internal static class GtfsEndpoints
{
    public const long MaxFeedBytes = 200 * 1024 * 1024;

    public static void MapGtfsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/gtfs/import", async (IFormFile feed, GtfsImportService service, CancellationToken ct) =>
            {
                if (feed.Length == 0 || feed.Length > MaxFeedBytes)
                    return Results.Problem(statusCode: StatusCodes.Status400BadRequest,
                        title: "Arquivo inválido", detail: "Envie o .zip do feed GTFS (até 200 MB).");

                await using var stream = feed.OpenReadStream();
                using var source = GtfsFeedSource.FromZip(stream);
                return Results.Ok(await service.ImportAsync(source, ct));
            })
            .RequireAuthorization(Policies.Admin)
            .DisableAntiforgery()
            .WithRequestTimeout(TimeSpan.FromMinutes(10))
            .WithTags("GTFS")
            .WithSummary("Importa um feed GTFS (.zip). Reimportar atualiza paradas e linhas pelo id do GTFS");
    }
}
