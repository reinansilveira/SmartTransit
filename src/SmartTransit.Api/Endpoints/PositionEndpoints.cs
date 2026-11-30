using SmartTransit.Api.Infrastructure;
using SmartTransit.Application.Common;
using SmartTransit.Application.Tracking;

namespace SmartTransit.Api.Endpoints;

internal static class PositionEndpoints
{
    public static void MapPositionEndpoints(this IEndpointRouteBuilder app)
    {
        var positions = app.MapGroup("/api/positions")
            .WithTags("Rastreamento")
            .RequireAuthorization(Policies.Tracker);

        positions.MapPost("/", async (PositionReportRequest request, TrackingService service, CancellationToken ct) =>
            {
                await service.IngestAsync(request, ct);
                return TypedResults.Accepted((string?)null);
            })
            .WithSummary("Recebe uma leitura de GPS. Responde 202: a gravação acontece em lote, em segundo plano")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);

        positions.MapPost("/batch", async (PositionBatchRequest request, TrackingService service, HttpContext http,
                CancellationToken ct) =>
            {
                var result = await service.IngestBatchAsync(request.Positions, ct);
                if (result.Rejected.Any(r => r.Reason == TrackingService.QueueFullReason))
                {
                    if (result.Accepted == 0)
                        throw new IngestionOverloadedException();
                    // Aceite parcial: o cliente reenvia só os itens recusados, depois do intervalo.
                    http.Response.Headers.RetryAfter = "1";
                }
                return TypedResults.Accepted((string?)null, result);
            })
            .WithSummary($"Recebe até {PositionBatchRequest.MaxItems} leituras de uma vez e informa as recusadas")
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
    }
}
