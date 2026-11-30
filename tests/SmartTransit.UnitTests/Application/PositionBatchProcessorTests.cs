using Microsoft.Extensions.Logging.Abstractions;
using SmartTransit.Application.Tracking;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;
using SmartTransit.Infrastructure.Tracking;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class PositionBatchProcessorTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly InMemoryLivePositionStore _live = new();
    private readonly FakeBroadcaster _broadcaster = new();
    private readonly FakePositionHistory _history = new();
    private readonly PositionBatchProcessor _processor;

    public PositionBatchProcessorTests()
    {
        _processor = new PositionBatchProcessor(_live, _broadcaster, _history, Metrics.Create(),
            NullLogger<PositionBatchProcessor>.Instance);
    }

    private static VehiclePosition At(long vehicleId, int secondsAgo) =>
        VehiclePosition.Create(vehicleId, 1, new GeoCoordinate(-10.9, -37.0), 20, null, Now.AddSeconds(-secondsAgo), Now);

    [Fact]
    public async Task Historico_recebe_tudo_e_o_mapa_so_a_leitura_mais_recente_de_cada_veiculo()
    {
        var newest = At(1, 0);

        await _processor.ProcessAsync([At(1, 10), newest, At(1, 5), At(2, 3)]);

        Assert.Equal(4, _history.Items.Count);
        Assert.Equal(2, _broadcaster.Sent.Count);
        Assert.Same(newest, _broadcaster.Sent.Single(p => p.VehicleId == 1));
        Assert.Same(newest, await _live.GetAsync(1));
    }

    [Fact]
    public async Task Leitura_atrasada_nao_sobrescreve_posicao_mais_nova_nem_e_transmitida()
    {
        await _processor.ProcessAsync([At(1, 0)]);
        _broadcaster.Sent.Clear();

        await _processor.ProcessAsync([At(1, 30)]);

        Assert.Empty(_broadcaster.Sent);
        Assert.Equal(Now, (await _live.GetAsync(1))!.RecordedAt);
        Assert.Equal(2, _history.Items.Count); // o histórico guarda mesmo fora de ordem
    }

    [Fact]
    public async Task Falha_no_historico_nao_impede_o_tempo_real()
    {
        _history.Fail = true;

        await _processor.ProcessAsync([At(1, 0)]);

        Assert.Single(_broadcaster.Sent);
        Assert.NotNull(await _live.GetAsync(1));
    }
}
