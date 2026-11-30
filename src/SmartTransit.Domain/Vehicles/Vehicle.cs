using SmartTransit.Domain.Common;

namespace SmartTransit.Domain.Vehicles;

public class Vehicle
{
    public long Id { get; private set; }

    /// <summary>Prefixo pintado no ônibus, único na frota.</summary>
    public string Prefix { get; private set; } = null!;

    public string Model { get; private set; } = null!;

    /// <summary>Linha em que o veículo está operando. Nulo quando está na garagem.</summary>
    public long? LineId { get; private set; }

    private Vehicle() { }

    public Vehicle(string prefix, string model, long? lineId = null)
    {
        Update(prefix, model, lineId);
    }

    public void Update(string prefix, string model, long? lineId)
    {
        Prefix = Guard.NotBlank(prefix, "Prefixo", 32).ToUpperInvariant();
        Model = Guard.NotBlank(model, "Modelo", 100);
        LineId = lineId;
    }

    public void AssignToLine(long? lineId) => LineId = lineId;
}
