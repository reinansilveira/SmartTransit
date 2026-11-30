namespace SmartTransit.Domain.Lines;

/// <summary>Parada dentro do itinerário de uma linha. A ordem vem de <see cref="Sequence"/>.</summary>
public class LineStop
{
    public long LineId { get; private set; }
    public long StopId { get; private set; }
    public int Sequence { get; internal set; }

    private LineStop() { }

    internal LineStop(long stopId, int sequence)
    {
        StopId = stopId;
        Sequence = sequence;
    }
}
