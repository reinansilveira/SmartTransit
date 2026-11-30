using System.Text.Json;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Infrastructure.Tracking;

/// <summary>Formato compacto da última posição guardada no Redis.</summary>
internal sealed record LivePositionSnapshot(long V, long? L, double La, double Lo, double S, double? H, long T, long R)
{
    public static string Serialize(VehiclePosition p) => JsonSerializer.Serialize(new LivePositionSnapshot(
        p.VehicleId, p.LineId, p.Location.Latitude, p.Location.Longitude, p.SpeedKmh, p.Heading,
        p.RecordedAt.ToUnixTimeMilliseconds(), p.ReceivedAt.ToUnixTimeMilliseconds()));

    public static VehiclePosition? Deserialize(string? json)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        var s = JsonSerializer.Deserialize<LivePositionSnapshot>(json)!;
        return VehiclePosition.Restore(s.V, s.L, new GeoCoordinate(s.La, s.Lo), s.S, s.H,
            DateTimeOffset.FromUnixTimeMilliseconds(s.T), DateTimeOffset.FromUnixTimeMilliseconds(s.R));
    }
}
