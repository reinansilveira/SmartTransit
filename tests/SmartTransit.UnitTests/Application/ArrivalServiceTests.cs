using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SmartTransit.Application.Arrivals;
using SmartTransit.Application.Tracking;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Tracking;
using SmartTransit.Domain.Vehicles;
using SmartTransit.Infrastructure.Tracking;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class ArrivalServiceTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeStopRepository _stops = new();
    private readonly FakeLineRepository _lines = new();
    private readonly FakeVehicleRepository _vehicles = new();
    private readonly InMemoryLivePositionStore _live = new();
    private readonly FakePositionHistory _history = new() { AverageSpeed = 36 };
    private readonly ArrivalService _service;
    private readonly Line _line;

    public ArrivalServiceTests()
    {
        _service = new ArrivalService(_stops, _lines, _vehicles, _live, _history,
            new MemoryCache(new MemoryCacheOptions()), Options.Create(new TrackingOptions()), _clock);

        for (var i = 0; i < 4; i++)
            _stops.Seed($"P{i}", i * 0.01, 0);

        _line = new Line("101", "Teste");
        _line.SetStops([1, 2, 3, 4]);
        _lines.Add(_line);
    }

    private async Task BusAtAsync(string prefix, double latitude, TimeSpan age, double speedKmh = 30)
    {
        var vehicle = new Vehicle(prefix, "Ônibus", _line.Id);
        _vehicles.Add(vehicle);
        var at = _clock.GetUtcNow() - age;
        await _live.UpsertAsync([VehiclePosition.Create(vehicle.Id, _line.Id, new GeoCoordinate(latitude, 0), speedKmh, 0, at, at)]);
    }

    [Fact]
    public async Task Lista_os_onibus_que_ainda_vao_passar_do_mais_proximo_ao_mais_distante()
    {
        await BusAtAsync("LONGE", 0.000, TimeSpan.Zero);
        await BusAtAsync("PERTO", 0.015, TimeSpan.Zero);
        await BusAtAsync("JA-PASSOU", 0.025, TimeSpan.Zero);

        var result = await _service.GetArrivalsAsync(stopId: 3, limit: 10);

        Assert.Equal(["PERTO", "LONGE"], result.Arrivals.Select(a => a.VehiclePrefix));
        var perto = result.Arrivals[0];
        Assert.Equal(0, perto.StopsAway);
        Assert.InRange(perto.EtaSeconds, 50, 60);
        Assert.Equal(_clock.GetUtcNow().AddSeconds(perto.EtaSeconds), perto.ExpectedAt);
    }

    [Fact]
    public async Task Ordena_pelo_horario_previsto_e_nao_pelo_tempo_de_viagem()
    {
        await BusAtAsync("LEITURA-ANTIGA", 0.000, TimeSpan.FromMinutes(3));
        await BusAtAsync("LEITURA-NOVA", 0.012, TimeSpan.Zero);

        var result = await _service.GetArrivalsAsync(stopId: 3, limit: 10);

        Assert.Equal(["LEITURA-ANTIGA", "LEITURA-NOVA"], result.Arrivals.Select(a => a.VehiclePrefix));
        Assert.True(result.Arrivals[0].EtaSeconds > result.Arrivals[1].EtaSeconds);
        Assert.True(result.Arrivals[0].ExpectedAt < result.Arrivals[1].ExpectedAt);
    }

    [Fact]
    public async Task Ignora_veiculo_sem_sinal_recente()
    {
        await BusAtAsync("SEM-SINAL", 0.000, TimeSpan.FromMinutes(10));

        var result = await _service.GetArrivalsAsync(stopId: 3, limit: 10);

        Assert.Empty(result.Arrivals);
    }
}
