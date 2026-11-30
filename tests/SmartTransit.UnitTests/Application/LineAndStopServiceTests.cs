using SmartTransit.Application.Common;
using SmartTransit.Application.Lines;
using SmartTransit.Application.Stops;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class LineAndStopServiceTests
{
    private readonly FakeStopRepository _stops = new();
    private readonly FakeLineRepository _lines = new();
    private readonly FakeUnitOfWork _uow = new();
    private readonly LineService _lineService;
    private readonly StopService _stopService;

    public LineAndStopServiceTests()
    {
        _lineService = new LineService(_lines, _stops, _uow);
        _stopService = new StopService(_stops, _lines, _uow);
        _stops.Seed("A", -10.90, -37.05);
        _stops.Seed("B", -10.91, -37.05);
        _stops.Seed("C", -10.92, -37.05);
    }

    [Fact]
    public async Task Cria_linha_com_itinerario_e_devolve_as_paradas_em_ordem()
    {
        var line = await _lineService.CreateAsync(new CreateLineRequest("101", "Centro", "#ff0000", [3, 1]));

        Assert.Equal(["C", "A"], line.Stops.Select(s => s.Name));
        Assert.Equal("FF0000", line.Color);
        Assert.Equal(1, _uow.Saves);
    }

    [Fact]
    public async Task Recusa_itinerario_com_parada_inexistente_informando_quais()
    {
        var ex = await Assert.ThrowsAsync<NotFoundException>(() =>
            _lineService.CreateAsync(new CreateLineRequest("101", "Centro", null, [1, 42, 43])));

        Assert.Contains("42, 43", ex.Message);
        Assert.Empty(_lines.Items);
    }

    [Fact]
    public async Task Adicionar_parada_repetida_e_conflito()
    {
        var line = await _lineService.CreateAsync(new CreateLineRequest("101", "Centro", null, [1, 2]));

        await Assert.ThrowsAsync<ConflictException>(() => _lineService.AddStopAsync(line.Id, new AddLineStopRequest(2)));
    }

    [Fact]
    public async Task Remover_parada_fora_da_linha_e_404()
    {
        var line = await _lineService.CreateAsync(new CreateLineRequest("101", "Centro", null, [1]));

        await Assert.ThrowsAsync<NotFoundException>(() => _lineService.RemoveStopAsync(line.Id, 3));
    }

    [Fact]
    public async Task Nao_apaga_parada_que_esta_em_uma_linha()
    {
        _stops.UsedByLine = id => id == 1;

        await Assert.ThrowsAsync<ConflictException>(() => _stopService.DeleteAsync(1));
        await _stopService.DeleteAsync(2);

        Assert.DoesNotContain(_stops.Items, s => s.Id == 2);
    }

    [Fact]
    public async Task Busca_de_paradas_proximas_limita_o_raio_maximo()
    {
        var all = await _stopService.GetNearbyAsync(-10.90, -37.05, radiusMeters: 1_000_000, limit: 10);
        var close = await _stopService.GetNearbyAsync(-10.90, -37.05, radiusMeters: 1_200, limit: 10);

        Assert.Equal(3, all.Count); // 1.000 km vira 5 km, que ainda cobre as três
        Assert.Equal(["A", "B"], close.Select(s => s.Name));
    }
}
