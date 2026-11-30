namespace SmartTransit.Infrastructure.Persistence;

/// <summary>Linha da tabela de histórico. Gravada via COPY binário, não pelo change tracker.</summary>
internal sealed class PositionRecord
{
    public long Id { get; set; }
    public long VehicleId { get; set; }
    public long? LineId { get; set; }
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public double SpeedKmh { get; set; }
    public double? Heading { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
}
