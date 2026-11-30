using SmartTransit.Api.Infrastructure;
using SmartTransit.Application.Common;
using SmartTransit.Application.Lines;
using SmartTransit.Application.Tracking;
using SmartTransit.Application.Vehicles;

namespace SmartTransit.Api.Endpoints;

internal static class LineEndpoints
{
    public static void MapLineEndpoints(this IEndpointRouteBuilder app)
    {
        var lines = app.MapGroup("/api/lines").WithTags("Linhas").RequireRateLimiting("public");

        lines.MapGet("/", (string? search, int? page, int? pageSize, LineService service, CancellationToken ct) =>
                service.ListAsync(search, new PageRequest(page, pageSize), ct))
            .WithSummary("Lista linhas (busca por número ou nome)");

        lines.MapGet("/{id:long}", (long id, LineService service, CancellationToken ct) => service.GetAsync(id, ct))
            .WithSummary("Linha com o itinerário em ordem")
            .ProducesProblem(StatusCodes.Status404NotFound);

        lines.MapGet("/{id:long}/vehicles", (long id, int? page, int? pageSize, VehicleService service,
                    CancellationToken ct) =>
                service.ListAsync(id, new PageRequest(page, pageSize), ct))
            .WithSummary("Veículos alocados na linha");

        lines.MapGet("/{id:long}/live", (long id, TrackingService service, CancellationToken ct) =>
                service.GetLiveByLineAsync(id, ct))
            .WithSummary("Última posição de cada veículo da linha");

        var admin = lines.MapGroup("/").RequireAuthorization(Policies.Admin);

        admin.MapPost("/", async (CreateLineRequest request, LineService service, CancellationToken ct) =>
            {
                var line = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/lines/{line.Id}", line);
            })
            .WithSummary("Cadastra linha, opcionalmente já com o itinerário");

        admin.MapPut("/{id:long}", (long id, UpdateLineRequest request, LineService service, CancellationToken ct) =>
                service.UpdateAsync(id, request, ct))
            .WithSummary("Atualiza número, nome e cor");

        admin.MapPut("/{id:long}/stops", (long id, SetLineStopsRequest request, LineService service,
                    CancellationToken ct) =>
                service.SetStopsAsync(id, request, ct))
            .WithSummary("Substitui o itinerário inteiro (a ordem da lista é a ordem das paradas)");

        admin.MapPost("/{id:long}/stops", (long id, AddLineStopRequest request, LineService service,
                    CancellationToken ct) =>
                service.AddStopAsync(id, request, ct))
            .WithSummary("Insere uma parada no itinerário");

        admin.MapDelete("/{id:long}/stops/{stopId:long}", (long id, long stopId, LineService service,
                    CancellationToken ct) =>
                service.RemoveStopAsync(id, stopId, ct))
            .WithSummary("Tira uma parada do itinerário");

        admin.MapDelete("/{id:long}", async (long id, LineService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Remove linha (os veículos dela ficam sem linha)");
    }
}
