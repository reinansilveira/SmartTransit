using System.ComponentModel.DataAnnotations;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Application.Tracking;

/// <param name="RecordedAt">Horário da leitura no GPS. Sem valor, usa o horário de recebimento.</param>
public sealed record PositionReportRequest(
    [property: Range(1, long.MaxValue)] long VehicleId,
    [property: Range(-90, 90)] double Latitude,
    [property: Range(-180, 180)] double Longitude,
    [property: Range(0, VehiclePosition.MaxSpeedKmh)] double SpeedKmh = 0,
    [property: Range(0, 359.999)] double? Heading = null,
    DateTimeOffset? RecordedAt = null);

public sealed record PositionBatchRequest(
    [property: Required, MinLength(1), MaxLength(PositionBatchRequest.MaxItems)] IReadOnlyList<PositionReportRequest> Positions)
{
    public const int MaxItems = 1_000;
}

public sealed record RejectedPosition(int Index, long VehicleId, string Reason);

public sealed record IngestResult(int Accepted, IReadOnlyList<RejectedPosition> Rejected);

public sealed record LivePositionResponse(
    long VehicleId,
    long? LineId,
    double Latitude,
    double Longitude,
    double SpeedKmh,
    double? Heading,
    DateTimeOffset RecordedAt)
{
    public static LivePositionResponse From(VehiclePosition p) => new(
        p.VehicleId, p.LineId, p.Location.Latitude, p.Location.Longitude, p.SpeedKmh, p.Heading, p.RecordedAt);
}

public sealed record NearbyVehicleResponse(LivePositionResponse Position, double DistanceMeters);
