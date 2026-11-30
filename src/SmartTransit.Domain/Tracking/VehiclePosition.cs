using SmartTransit.Domain.Common;
using SmartTransit.Domain.Geo;

namespace SmartTransit.Domain.Tracking;

/// <summary>Leitura de GPS enviada por um veículo. Imutável: o histórico só recebe inserções.</summary>
public sealed record VehiclePosition
{
    public const double MaxSpeedKmh = 150;

    /// <summary>Tolerância para relógio do GPS adiantado em relação ao servidor.</summary>
    public static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(2);

    /// <summary>Leituras mais velhas que isso são descartadas: não servem para tempo real.</summary>
    public static readonly TimeSpan MaxAge = TimeSpan.FromHours(24);

    public long VehicleId { get; }
    public long? LineId { get; }
    public GeoCoordinate Location { get; }
    public double SpeedKmh { get; }
    public double? Heading { get; }
    public DateTimeOffset RecordedAt { get; }
    public DateTimeOffset ReceivedAt { get; }

    private VehiclePosition(long vehicleId, long? lineId, GeoCoordinate location, double speedKmh, double? heading,
        DateTimeOffset recordedAt, DateTimeOffset receivedAt)
    {
        VehicleId = vehicleId;
        LineId = lineId;
        Location = location;
        SpeedKmh = speedKmh;
        Heading = heading;
        RecordedAt = recordedAt;
        ReceivedAt = receivedAt;
    }

    public static VehiclePosition Create(long vehicleId, long? lineId, GeoCoordinate location, double speedKmh,
        double? heading, DateTimeOffset recordedAt, DateTimeOffset now)
    {
        if (vehicleId <= 0)
            throw new DomainException("VehicleId inválido.");
        if (double.IsNaN(speedKmh) || speedKmh is < 0 or > MaxSpeedKmh)
            throw new DomainException($"Velocidade deve estar entre 0 e {MaxSpeedKmh} km/h.");
        if (heading is not null && (double.IsNaN(heading.Value) || heading is < 0 or >= 360))
            throw new DomainException("Direção (heading) deve estar entre 0 e 359 graus.");
        if (recordedAt > now + MaxClockSkew)
            throw new DomainException("Horário da posição está no futuro.");
        if (recordedAt < now - MaxAge)
            throw new DomainException("Posição antiga demais para ser registrada.");

        return new VehiclePosition(vehicleId, lineId, location, speedKmh, heading, recordedAt.ToUniversalTime(),
            now.ToUniversalTime());
    }

    /// <summary>Reconstrói uma posição já validada (leitura do cache ou do banco).</summary>
    public static VehiclePosition Restore(long vehicleId, long? lineId, GeoCoordinate location, double speedKmh,
        double? heading, DateTimeOffset recordedAt, DateTimeOffset receivedAt) =>
        new(vehicleId, lineId, location, speedKmh, heading, recordedAt, receivedAt);
}
