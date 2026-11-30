namespace SmartTransit.Application.Arrivals;

public sealed record ArrivalResponse(
    long VehicleId,
    string VehiclePrefix,
    long LineId,
    string LineCode,
    string LineName,
    int StopsAway,
    double DistanceMeters,
    int EtaSeconds,
    DateTimeOffset ExpectedAt,
    DateTimeOffset PositionRecordedAt);

public sealed record StopArrivalsResponse(long StopId, string StopName, DateTimeOffset GeneratedAt, IReadOnlyList<ArrivalResponse> Arrivals);
