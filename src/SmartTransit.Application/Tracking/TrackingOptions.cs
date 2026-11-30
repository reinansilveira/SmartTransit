namespace SmartTransit.Application.Tracking;

public sealed class TrackingOptions
{
    public const string Section = "Tracking";

    public int QueueCapacity { get; set; } = 100_000;

    public int BatchSize { get; set; } = 1_000;

    public TimeSpan FlushInterval { get; set; } = TimeSpan.FromMilliseconds(250);

    public TimeSpan LivePositionMaxAge { get; set; } = TimeSpan.FromMinutes(5);

    public TimeSpan AverageSpeedWindow { get; set; } = TimeSpan.FromMinutes(15);

    public TimeSpan HistoryRetention { get; set; } = TimeSpan.FromDays(7);
}
