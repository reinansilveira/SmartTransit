using System.Diagnostics.Metrics;

namespace SmartTransit.Application.Tracking;

/// <summary>Métricas da ingestão. Veja com: dotnet-counters monitor -n SmartTransit.Api --counters SmartTransit.Tracking</summary>
public sealed class TrackingMetrics : IDisposable
{
    public const string MeterName = "SmartTransit.Tracking";

    private readonly Meter _meter;

    public TrackingMetrics(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(MeterName);
        Received = _meter.CreateCounter<long>("positions.received", "{position}", "Posições aceitas pela API");
        Rejected = _meter.CreateCounter<long>("positions.rejected", "{position}", "Posições recusadas na validação");
        Persisted = _meter.CreateCounter<long>("positions.persisted", "{position}", "Posições gravadas no histórico");
        Failed = _meter.CreateCounter<long>("positions.failed", "{position}", "Posições perdidas por erro de gravação");
        BatchDuration = _meter.CreateHistogram<double>("positions.batch.duration", "ms", "Tempo para processar um lote");
    }

    public Counter<long> Received { get; }
    public Counter<long> Rejected { get; }
    public Counter<long> Persisted { get; }
    public Counter<long> Failed { get; }
    public Histogram<double> BatchDuration { get; }

    public void Dispose() => _meter.Dispose();
}
