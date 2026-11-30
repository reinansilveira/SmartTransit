using SmartTransit.Api.Infrastructure;
using SmartTransit.Application.Arrivals;
using SmartTransit.Application.Common;
using SmartTransit.Application.Stops;

namespace SmartTransit.Api.Endpoints;

internal static class StopEndpoints
{
    public static void MapStopEndpoints(this IEndpointRouteBuilder app)
    {
        var stops = app.MapGroup("/api/stops").WithTags("Paradas").RequireRateLimiting("public");

        stops.MapGet("/", (string? search, int? page, int? pageSize, StopService service, CancellationToken ct) =>
                service.ListAsync(search, new PageRequest(page, pageSize), ct))
            .WithSummary("Lista paradas (busca por nome ou código)");

        stops.MapGet("/nearby", (double lat, double lon, double? radius, int? limit, StopService service,
                    CancellationToken ct) =>
                service.GetNearbyAsync(lat, lon, radius ?? 500, limit ?? 20, ct))
            .WithSummary("Paradas a até 'radius' metros (padrão 500, máx. 5000), da mais próxima para a mais distante");

        stops.MapGet("/{id:long}", (long id, StopService service, CancellationToken ct) => service.GetAsync(id, ct))
            .WithSummary("Detalhe de uma parada")
            .ProducesProblem(StatusCodes.Status404NotFound);

        stops.MapGet("/{id:long}/lines", (long id, StopService service, CancellationToken ct) =>
                service.GetLinesAsync(id, ct))
            .WithSummary("Linhas que passam na parada");

        stops.MapGet("/{id:long}/arrivals", (long id, int? limit, ArrivalService service, CancellationToken ct) =>
                service.GetArrivalsAsync(id, limit ?? 10, ct))
            .WithSummary("Próximos ônibus e previsão de chegada (ETA)");

        var admin = stops.MapGroup("/").RequireAuthorization(Policies.Admin);

        admin.MapPost("/", async (StopRequest request, StopService service, CancellationToken ct) =>
            {
                var stop = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/stops/{stop.Id}", stop);
            })
            .WithSummary("Cadastra parada");

        admin.MapPut("/{id:long}", (long id, StopRequest request, StopService service, CancellationToken ct) =>
                service.UpdateAsync(id, request, ct))
            .WithSummary("Atualiza parada");

        admin.MapDelete("/{id:long}", async (long id, StopService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Remove parada (recusa com 409 se estiver em alguma linha)")
            .ProducesProblem(StatusCodes.Status409Conflict);
    }
}
