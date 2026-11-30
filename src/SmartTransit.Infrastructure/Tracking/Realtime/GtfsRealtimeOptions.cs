namespace SmartTransit.Infrastructure.Tracking.Realtime;

public sealed class GtfsRealtimeOptions
{
    public const string Section = "GtfsRealtime";

    public bool Enabled { get; set; }
    public string? VehiclePositionsUrl { get; set; }
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);
}
