using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using SmartTransit.Application.Arrivals;
using SmartTransit.Application.Tracking;

namespace SmartTransit.IntegrationTests;

[Collection(ApiCollection.Name)]
public class TrackingTests(ApiFactory api)
{
    [Fact]
    public async Task Posicao_vira_ultima_posicao_no_Redis_e_historico_no_Postgres()
    {
        var admin = await api.CreateAdminClientAsync();
        var vehicle = await admin.CreateVehicleAsync(lineId: null);

        var response = await admin.PostAsJsonAsync("/api/positions",
            new PositionReportRequest(vehicle.Id, -10.93, -37.06, 32.5, 180));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var live = await TestData.EventuallyAsync(async () =>
        {
            var r = await admin.GetAsync($"/api/vehicles/{vehicle.Id}/position");
            return r.IsSuccessStatusCode ? await r.Content.ReadFromJsonAsync<LivePositionResponse>() : null;
        });
        var history = await TestData.EventuallyAsync(async () =>
        {
            var items = await admin.GetFromJsonAsync<List<LivePositionResponse>>($"/api/vehicles/{vehicle.Id}/positions");
            return items is { Count: > 0 } ? items : null;
        });

        Assert.Equal((-10.93, -37.06, 32.5), (live.Latitude, live.Longitude, live.SpeedKmh));
        Assert.Equal(180, Assert.Single(history).Heading);
    }

    [Fact]
    public async Task Lote_aceita_as_validas_e_detalha_as_recusadas()
    {
        var admin = await api.CreateAdminClientAsync();
        var vehicle = await admin.CreateVehicleAsync(lineId: null);

        var response = await admin.PostAsJsonAsync("/api/positions/batch", new PositionBatchRequest(
        [
            new PositionReportRequest(vehicle.Id, -10.9, -37.0, 20),
            new PositionReportRequest(999_999, -10.9, -37.0, 20),
            new PositionReportRequest(vehicle.Id, -10.9, -37.0, 20, RecordedAt: DateTimeOffset.UtcNow.AddHours(1)),
        ]));
        var result = await response.Content.ReadFromJsonAsync<IngestResult>();

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal(1, result!.Accepted);
        Assert.Equal([1, 2], result.Rejected.Select(r => r.Index));
    }

    [Fact]
    public async Task Veiculo_inexistente_volta_404()
    {
        var admin = await api.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/positions", new PositionReportRequest(888_888, -10.9, -37.0));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Mapa_recebe_a_posicao_pelo_SignalR()
    {
        var admin = await api.CreateAdminClientAsync();
        var line = await admin.CreateLineAsync();
        var vehicle = await admin.CreateVehicleAsync(line.Id);

        var received = new TaskCompletionSource<LivePositionResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var hub = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, "hubs/tracking"), o =>
            {
                o.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        hub.On<List<LivePositionResponse>>("Positions", positions =>
        {
            if (positions.FirstOrDefault(p => p.VehicleId == vehicle.Id) is { } mine)
                received.TrySetResult(mine);
        });
        await hub.StartAsync();
        await hub.InvokeAsync("SubscribeToLine", line.Id);

        await admin.PostAsJsonAsync("/api/positions", new PositionReportRequest(vehicle.Id, -10.92, -37.05, 25));

        var position = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(line.Id, position.LineId);
    }

    [Fact]
    public async Task Previsao_de_chegada_na_parada()
    {
        var admin = await api.CreateAdminClientAsync();
        // Três paradas a ~1,1 km uma da outra, rumo ao sul.
        var a = await admin.CreateStopAsync(-11.10, -37.20);
        var b = await admin.CreateStopAsync(-11.11, -37.20);
        var c = await admin.CreateStopAsync(-11.12, -37.20);
        var line = await admin.CreateLineAsync(a.Id, b.Id, c.Id);
        var vehicle = await admin.CreateVehicleAsync(line.Id);

        await admin.PostAsJsonAsync("/api/positions", new PositionReportRequest(vehicle.Id, -11.105, -37.20, 30, 180));

        var arrivals = await TestData.EventuallyAsync(async () =>
        {
            var r = await admin.GetFromJsonAsync<StopArrivalsResponse>($"/api/stops/{c.Id}/arrivals");
            return r!.Arrivals.Count > 0 ? r : null;
        });

        var arrival = Assert.Single(arrivals.Arrivals);
        Assert.Equal((vehicle.Id, vehicle.Prefix, 1), (arrival.VehicleId, arrival.VehiclePrefix, arrival.StopsAway));
        Assert.InRange(arrival.DistanceMeters, 1_600, 1_740); // meio trecho + trecho inteiro
        Assert.InRange(arrival.EtaSeconds, 180, 220);          // ~1,67 km a 30 km/h
    }

    [Fact]
    public async Task Onibus_proximos_vem_do_indice_geografico_do_Redis()
    {
        var admin = await api.CreateAdminClientAsync();
        var vehicle = await admin.CreateVehicleAsync(lineId: null);
        await admin.PostAsJsonAsync("/api/positions", new PositionReportRequest(vehicle.Id, -12.50, -38.50, 10));

        var nearby = await TestData.EventuallyAsync(async () =>
        {
            var r = await admin.GetFromJsonAsync<List<NearbyVehicleResponse>>("/api/vehicles/nearby?lat=-12.501&lon=-38.50&radius=500");
            return r is { Count: > 0 } ? r : null;
        });

        var found = Assert.Single(nearby);
        Assert.Equal(vehicle.Id, found.Position.VehicleId);
        Assert.InRange(found.DistanceMeters, 100, 120);
    }
}
