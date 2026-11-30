using SmartTransit.Api.Infrastructure;
using SmartTransit.Application.Common;
using SmartTransit.Application.Tracking;
using SmartTransit.Application.Vehicles;

namespace SmartTransit.Api.Endpoints;

internal static class VehicleEndpoints
{
    public static void MapVehicleEndpoints(this IEndpointRouteBuilder app)
    {
        var vehicles = app.MapGroup("/api/vehicles").WithTags("Veículos").RequireRateLimiting("public");

        vehicles.MapGet("/", (long? lineId, int? page, int? pageSize, VehicleService service, CancellationToken ct) =>
                service.ListAsync(lineId, new PageRequest(page, pageSize), ct))
            .WithSummary("Lista a frota");

        vehicles.MapGet("/nearby", (double lat, double lon, double? radius, int? limit, TrackingService service,
                    CancellationToken ct) =>
                service.GetNearbyAsync(lat, lon, radius ?? 1000, limit ?? 20, ct))
            .WithSummary("Veículos a até 'radius' metros agora (padrão 1000)");

        vehicles.MapGet("/live", (TrackingService service, CancellationToken ct) => service.GetLiveAllAsync(ct))
            .WithSummary("Última posição de todos os veículos com sinal recente");

        vehicles.MapGet("/{id:long}", (long id, VehicleService service, CancellationToken ct) => service.GetAsync(id, ct))
            .WithSummary("Detalhe de um veículo")
            .ProducesProblem(StatusCodes.Status404NotFound);

        vehicles.MapGet("/{id:long}/position", (long id, TrackingService service, CancellationToken ct) =>
                service.GetLiveAsync(id, ct))
            .WithSummary("Última posição conhecida (se recebida nos últimos minutos)")
            .ProducesProblem(StatusCodes.Status404NotFound);

        vehicles.MapGet("/{id:long}/positions", (long id, DateTimeOffset? from, DateTimeOffset? to, int? limit,
                    TrackingService service, CancellationToken ct) =>
                service.GetHistoryAsync(id, from, to, limit ?? 1000, ct))
            .RequireAuthorization(Policies.Admin)
            .WithSummary("Histórico de posições (padrão: última hora, mais recente primeiro)");

        var admin = vehicles.MapGroup("/").RequireAuthorization(Policies.Admin);

        admin.MapPost("/", async (VehicleRequest request, VehicleService service, CancellationToken ct) =>
            {
                var vehicle = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/vehicles/{vehicle.Id}", vehicle);
            })
            .WithSummary("Cadastra veículo");

        admin.MapPut("/{id:long}", (long id, VehicleRequest request, VehicleService service, CancellationToken ct) =>
                service.UpdateAsync(id, request, ct))
            .WithSummary("Atualiza veículo ou troca de linha");

        admin.MapDelete("/{id:long}", async (long id, VehicleService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Remove veículo");
    }
}
