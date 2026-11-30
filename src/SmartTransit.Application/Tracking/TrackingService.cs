using Microsoft.Extensions.Options;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Common;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Application.Tracking;

public sealed class TrackingService(
    IPositionQueue queue,
    IVehicleDirectory directory,
    ILivePositionStore liveStore,
    IPositionHistory history,
    TrackingMetrics metrics,
    IOptions<TrackingOptions> options,
    TimeProvider clock)
{
    public const double MaxNearbyRadiusMeters = 5_000;
    public const int MaxHistoryItems = 5_000;

    private readonly TrackingOptions _options = options.Value;

    public async Task IngestAsync(PositionReportRequest request, CancellationToken ct = default)
    {
        var result = await IngestBatchAsync([request], ct);
        if (result.Rejected is [var rejected])
        {
            if (rejected.Reason == QueueFullReason)
                throw new IngestionOverloadedException();
            if (rejected.Reason == UnknownVehicleReason)
                throw new NotFoundException("Veículo", rejected.VehicleId);
            throw new DomainException(rejected.Reason);
        }
    }

    public async Task<IngestResult> IngestBatchAsync(IReadOnlyList<PositionReportRequest> requests, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();
        var rejected = new List<RejectedPosition>();
        var accepted = 0;

        for (var i = 0; i < requests.Count; i++)
        {
            var request = requests[i];
            var vehicle = await directory.FindAsync(request.VehicleId, ct);
            if (vehicle is null)
            {
                rejected.Add(new RejectedPosition(i, request.VehicleId, UnknownVehicleReason));
                continue;
            }

            VehiclePosition position;
            try
            {
                position = VehiclePosition.Create(vehicle.Id, vehicle.LineId,
                    new GeoCoordinate(request.Latitude, request.Longitude), request.SpeedKmh, request.Heading,
                    request.RecordedAt ?? now, now);
            }
            catch (DomainException ex)
            {
                rejected.Add(new RejectedPosition(i, request.VehicleId, ex.Message));
                continue;
            }

            if (!queue.TryEnqueue(position))
            {
                rejected.Add(new RejectedPosition(i, request.VehicleId, QueueFullReason));
                continue;
            }

            accepted++;
        }

        metrics.Received.Add(accepted);
        metrics.Rejected.Add(rejected.Count);
        return new IngestResult(accepted, rejected);
    }

    public async Task<LivePositionResponse> GetLiveAsync(long vehicleId, CancellationToken ct = default)
    {
        var position = await liveStore.GetAsync(vehicleId, ct);
        if (position is null || !IsFresh(position))
            throw new NotFoundException("Posição atual do veículo", vehicleId);
        return LivePositionResponse.From(position);
    }

    public async Task<IReadOnlyList<LivePositionResponse>> GetLiveAllAsync(CancellationToken ct = default)
    {
        var positions = await liveStore.GetAllAsync(ct);
        return positions.Where(IsFresh).Select(LivePositionResponse.From).ToList();
    }

    public async Task<IReadOnlyList<LivePositionResponse>> GetLiveByLineAsync(long lineId, CancellationToken ct = default)
    {
        var positions = await liveStore.GetByLineAsync(lineId, ct);
        return positions.Where(IsFresh).OrderBy(p => p.VehicleId).Select(LivePositionResponse.From).ToList();
    }

    public async Task<IReadOnlyList<NearbyVehicleResponse>> GetNearbyAsync(double latitude, double longitude,
        double radiusMeters, int limit, CancellationToken ct = default)
    {
        var center = new GeoCoordinate(latitude, longitude);
        var found = await liveStore.GetNearbyAsync(center, Math.Clamp(radiusMeters, 1, MaxNearbyRadiusMeters),
            Math.Clamp(limit, 1, 100), ct);
        return found
            .Where(f => IsFresh(f.Position))
            .Select(f => new NearbyVehicleResponse(LivePositionResponse.From(f.Position), Math.Round(f.DistanceMeters, 1)))
            .ToList();
    }

    public async Task<IReadOnlyList<LivePositionResponse>> GetHistoryAsync(long vehicleId, DateTimeOffset? from,
        DateTimeOffset? to, int limit, CancellationToken ct = default)
    {
        var end = to ?? clock.GetUtcNow();
        var start = from ?? end.AddHours(-1);
        if (start > end)
            throw new DomainException("'from' deve ser anterior a 'to'.");
        if (end - start > TimeSpan.FromDays(7))
            throw new DomainException("O intervalo máximo de consulta é de 7 dias.");

        var positions = await history.GetAsync(vehicleId, start, end, Math.Clamp(limit, 1, MaxHistoryItems), ct);
        return positions.Select(LivePositionResponse.From).ToList();
    }

    private bool IsFresh(VehiclePosition position) =>
        clock.GetUtcNow() - position.RecordedAt <= _options.LivePositionMaxAge;

    public const string UnknownVehicleReason = "Veículo não cadastrado.";
    public const string QueueFullReason = "Fila cheia, reenvie em instantes.";
}
