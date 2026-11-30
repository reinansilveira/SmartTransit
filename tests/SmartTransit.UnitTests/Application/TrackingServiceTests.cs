using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Application.Tracking;
using SmartTransit.Infrastructure.Tracking;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class TrackingServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly PositionQueue _queue;
    private readonly TrackingService _service;

    public TrackingServiceTests() : this(capacity: 100) { }

    private TrackingServiceTests(int capacity)
    {
        var options = Options.Create(new TrackingOptions { QueueCapacity = capacity });
        _queue = new PositionQueue(options);
        _service = new TrackingService(_queue, new FakeVehicleDirectory(new VehicleInfo(1, "001-01", 10)),
            new InMemoryLivePositionStore(), new FakePositionHistory(), Metrics.Create(), options, _clock);
    }

    private static PositionReportRequest Report(long vehicleId = 1, double speed = 30) =>
        new(vehicleId, -10.91, -37.05, speed, 90);

    [Fact]
    public async Task Enfileira_posicao_valida_com_a_linha_atual_do_veiculo()
    {
        var result = await _service.IngestBatchAsync([Report()]);

        Assert.Equal(1, result.Accepted);
        Assert.Empty(result.Rejected);
        Assert.True(_queue.Reader.TryRead(out var queued));
        Assert.Equal(10, queued.LineId);
        Assert.Equal(_clock.GetUtcNow(), queued.RecordedAt);
    }

    [Fact]
    public async Task Lote_informa_quais_posicoes_foram_recusadas_e_por_que()
    {
        var result = await _service.IngestBatchAsync([Report(), Report(vehicleId: 99), Report(speed: 500)]);

        Assert.Equal(1, result.Accepted);
        Assert.Collection(result.Rejected,
            r => Assert.Equal((1, 99L, TrackingService.UnknownVehicleReason), (r.Index, r.VehicleId, r.Reason)),
            r => Assert.Equal(2, r.Index));
    }

    [Fact]
    public async Task Posicao_unica_de_veiculo_desconhecido_vira_404()
    {
        await Assert.ThrowsAsync<NotFoundException>(() => _service.IngestAsync(Report(vehicleId: 99)));
    }

    [Fact]
    public async Task Fila_cheia_sinaliza_sobrecarga_em_vez_de_travar_a_requisicao()
    {
        var service = new TrackingServiceTests(capacity: 1)._service;
        await service.IngestAsync(Report());

        await Assert.ThrowsAsync<IngestionOverloadedException>(() => service.IngestAsync(Report()));
    }
}
