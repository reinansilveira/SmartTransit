using SmartTransit.Domain.Common;

namespace SmartTransit.Domain.Vehicles;

public class Vehicle
{
    public long Id { get; private set; }

    public string Prefix { get; private set; } = null!;

    public string Model { get; private set; } = null!;

    public long? LineId { get; private set; }

    public string? ExternalId { get; private set; }

    private Vehicle() { }

    public Vehicle(string prefix, string model, long? lineId = null, string? externalId = null)
    {
        Update(prefix, model, lineId);
        ExternalId = Guard.Optional(externalId, "Id externo", 64);
    }

    public const int MaxPrefixLength = 32;

    public static Vehicle FromRealtimeFeed(string externalId, long? lineId) =>
        new(PrefixForExternalId(externalId), "Ônibus (GTFS-Realtime)", lineId, externalId);

    public static string PrefixForExternalId(string externalId)
    {
        var trimmed = externalId.Trim();
        return (trimmed.Length <= MaxPrefixLength ? trimmed : trimmed[^MaxPrefixLength..]).ToUpperInvariant();
    }

    public void Update(string prefix, string model, long? lineId)
    {
        Prefix = Guard.NotBlank(prefix, "Prefixo", MaxPrefixLength).ToUpperInvariant();
        Model = Guard.NotBlank(model, "Modelo", 100);
        LineId = lineId;
    }

    public void AssignToLine(long? lineId) => LineId = lineId;
}
