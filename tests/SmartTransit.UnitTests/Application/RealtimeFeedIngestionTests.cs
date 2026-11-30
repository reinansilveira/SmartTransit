using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Tracking;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Vehicles;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class RealtimeFeedIngestionTests
{
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
    private readonly FakeVehicleRepository _vehicles = new();
    private readonly FakeLineRepository _lines = new();
    private readonly FakeVehicleDirectory _directory = new();
    private readonly PositionQueue _queue = new(Options.Create(new TrackingOptions()));
    private readonly RealtimeFeedIngestion _ingestion;

    public RealtimeFeedIngestionTests()
    {
        _lines.Add(new Line("5401", "São Luiz / Dom Cabral", gtfsId: "561001"));
        _lines.Add(new Line("9501", "Bairro / Centro", gtfsId: "561002"));
        _ingestion = new RealtimeFeedIngestion(_vehicles, _lines, _directory, _queue, new FakeUnitOfWork(),
            new RealtimeFeedCheckpoint(), Metrics.Create(), new MemoryCache(new MemoryCacheOptions()), _clock);
    }

    private RealtimeVehicleReading Reading(string vehicle, string? route, int secondsAgo = 0, double speed = 25) =>
        new(vehicle, route, -19.92, -43.94, speed, 90, _clock.GetUtcNow().AddSeconds(-secondsAgo));

    private List<SmartTransit.Domain.Tracking.VehiclePosition> Drain()
    {
        var items = new List<SmartTransit.Domain.Tracking.VehiclePosition>();
        while (_queue.Reader.TryRead(out var p))
            items.Add(p);
        return items;
    }

    [Fact]
    public async Task Cadastra_os_onibus_do_feed_e_liga_cada_um_a_linha_pelo_numero_ou_pelo_id_GTFS()
    {
        var result = await _ingestion.IngestAsync([Reading("21303", "5401"), Reading("11192", "561002"), Reading("999", "LINHA-X")]);

        Assert.Equal((3, 3, 0, 1), (result.Enqueued, result.VehiclesCreated, result.Rejected, result.WithoutLine));
        Assert.Equal(1, _vehicles.Items.Single(v => v.ExternalId == "21303").LineId);
        Assert.Equal(2, _vehicles.Items.Single(v => v.ExternalId == "11192").LineId);
        Assert.Null(_vehicles.Items.Single(v => v.ExternalId == "999").LineId);
        Assert.Equal(3, Drain().Count);
    }

    [Fact]
    public async Task Leitura_repetida_entre_consultas_nao_duplica_o_historico()
    {
        await _ingestion.IngestAsync([Reading("21303", "5401", secondsAgo: 60)]);
        Drain();

        var repeated = await _ingestion.IngestAsync([Reading("21303", "5401", secondsAgo: 60)]);
        var newer = await _ingestion.IngestAsync([Reading("21303", "5401", secondsAgo: 10)]);

        Assert.Equal((0, 1), (repeated.Enqueued, repeated.Unchanged));
        Assert.Equal(1, newer.Enqueued);
        Assert.Single(Drain());
        Assert.Single(_vehicles.Items);
    }

    [Fact]
    public async Task Onibus_que_troca_de_linha_e_atualizado_e_sai_do_cache()
    {
        await _ingestion.IngestAsync([Reading("21303", "5401", secondsAgo: 60)]);
        var vehicle = _vehicles.Items.Single();

        await _ingestion.IngestAsync([Reading("21303", "9501")]);

        Assert.Equal(2, vehicle.LineId);
        Assert.Contains(vehicle.Id, _directory.Invalidated);
    }

    [Fact]
    public async Task Leitura_invalida_e_recusada_sem_derrubar_o_lote()
    {
        var result = await _ingestion.IngestAsync([Reading("1", "5401", secondsAgo: -3600), Reading("2", "5401")]);

        Assert.Equal((1, 1), (result.Enqueued, result.Rejected));
    }

    [Fact]
    public async Task Veiculo_ja_cadastrado_pelo_id_externo_nao_e_duplicado()
    {
        _vehicles.Add(new Vehicle("21303", "Ônibus", 1, "21303"));

        var result = await _ingestion.IngestAsync([Reading("21303", "5401")]);

        Assert.Equal(0, result.VehiclesCreated);
        Assert.Single(_vehicles.Items);
    }

    [Fact]
    public async Task Id_externo_longo_vira_prefixo_de_32_caracteres()
    {
        var uuid = "3f2b8c1e-9d4a-4f6b-a1c2-7e5d9b0a4c11";

        var result = await _ingestion.IngestAsync([Reading(uuid, "5401")]);

        var vehicle = Assert.Single(_vehicles.Items);
        Assert.Equal(1, result.Enqueued);
        Assert.Equal(uuid, vehicle.ExternalId);
        Assert.Equal(Vehicle.MaxPrefixLength, vehicle.Prefix.Length);
    }

    [Fact]
    public async Task Prefixo_ja_usado_recusa_so_aquele_onibus()
    {
        _vehicles.Add(new Vehicle("21303", "Cadastrado à mão"));

        var result = await _ingestion.IngestAsync([Reading("21303", "5401"), Reading("11192", "9501")]);

        Assert.Equal((1, 1, 1), (result.Enqueued, result.Rejected, result.VehiclesCreated));
        Assert.Equal(2, _vehicles.Items.Count);
    }

    [Fact]
    public async Task Gps_sem_sinal_em_zero_zero_e_recusado()
    {
        var semSinal = Reading("21303", "5401") with { Latitude = 0, Longitude = 0 };

        var result = await _ingestion.IngestAsync([semSinal, Reading("11192", "9501")]);

        Assert.Equal((1, 1), (result.Enqueued, result.Rejected));
        Assert.DoesNotContain(_vehicles.Items, v => v.ExternalId == "21303");
    }
}
