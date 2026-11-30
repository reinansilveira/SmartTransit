using System.Net;
using System.Net.Http.Json;
using SmartTransit.Application.Common;
using SmartTransit.Application.Lines;
using SmartTransit.Application.Stops;

namespace SmartTransit.IntegrationTests;

[Collection(ApiCollection.Name)]
public class StopAndLineTests(ApiFactory api)
{
    [Fact]
    public async Task Paradas_proximas_usam_o_PostGIS_e_vem_ordenadas_por_distancia()
    {
        // Pontos do feed de exemplo (importado na inicialização), perto da Praça Fausto Cardoso.
        var stops = await api.CreateClient().GetFromJsonAsync<List<NearbyStopResponse>>(
            "/api/stops/nearby?lat=-10.9115&lon=-37.0515&radius=600") ?? [];

        Assert.Equal(["Praça Fausto Cardoso", "Mercado Municipal"], stops.Take(2).Select(s => s.Name));
        Assert.All(stops, s => Assert.True(s.DistanceMeters <= 600));
        Assert.Equal(stops.OrderBy(s => s.DistanceMeters).Select(s => s.Id), stops.Select(s => s.Id));
        Assert.InRange(stops[1].DistanceMeters, 550, 562);
    }

    [Fact]
    public async Task Crud_de_parada()
    {
        var admin = await api.CreateAdminClientAsync();
        var stop = await admin.CreateStopAsync(-10.95, -37.07, "Parada CRUD");

        var updated = await admin.PutAsJsonAsync($"/api/stops/{stop.Id}", new StopRequest("Parada CRUD 2", -10.951, -37.071, "X1"));
        var fetched = await admin.GetFromJsonAsync<StopResponse>($"/api/stops/{stop.Id}");
        var deleted = await admin.DeleteAsync($"/api/stops/{stop.Id}");
        var missing = await admin.GetAsync($"/api/stops/{stop.Id}");

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(("Parada CRUD 2", "X1", -10.951), (fetched!.Name, fetched.Code, fetched.Latitude));
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task Coordenada_invalida_volta_400()
    {
        var admin = await api.CreateAdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/stops", new StopRequest("X", 200, -37));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Itinerario_pode_ser_editado_e_bloqueia_exclusao_da_parada()
    {
        var admin = await api.CreateAdminClientAsync();
        var a = await admin.CreateStopAsync(-11.00, -37.10);
        var b = await admin.CreateStopAsync(-11.01, -37.10);
        var c = await admin.CreateStopAsync(-11.02, -37.10);
        var line = await admin.CreateLineAsync(a.Id, c.Id);

        var added = await (await admin.PostAsJsonAsync($"/api/lines/{line.Id}/stops", new AddLineStopRequest(b.Id, 2)))
            .Content.ReadFromJsonAsync<LineResponse>();
        var duplicate = await admin.PostAsJsonAsync($"/api/lines/{line.Id}/stops", new AddLineStopRequest(b.Id));
        var blocked = await admin.DeleteAsync($"/api/stops/{a.Id}");
        var linesAtB = await admin.GetFromJsonAsync<List<LineSummaryResponse>>($"/api/stops/{b.Id}/lines");
        var removed = await (await admin.DeleteAsync($"/api/lines/{line.Id}/stops/{a.Id}"))
            .Content.ReadFromJsonAsync<LineResponse>();

        Assert.Equal([a.Id, b.Id, c.Id], added!.Stops.Select(s => s.StopId));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Equal(line.Id, Assert.Single(linesAtB!).Id);
        Assert.Equal([b.Id, c.Id], removed!.Stops.Select(s => s.StopId));
        Assert.Equal([1, 2], removed.Stops.Select(s => s.Sequence));
    }

    [Fact]
    public async Task Apagar_linha_deixa_o_veiculo_sem_linha()
    {
        var admin = await api.CreateAdminClientAsync();
        var line = await admin.CreateLineAsync();
        var vehicle = await admin.CreateVehicleAsync(line.Id);

        await admin.DeleteAsync($"/api/lines/{line.Id}");
        var after = await admin.GetFromJsonAsync<SmartTransit.Application.Vehicles.VehicleResponse>($"/api/vehicles/{vehicle.Id}");

        Assert.Null(after!.LineId);
    }

    [Fact]
    public async Task Listagem_e_paginada()
    {
        var page = await api.CreateClient().GetFromJsonAsync<PagedResult<StopResponse>>("/api/stops?page=1&pageSize=2");

        Assert.Equal(2, page!.Items.Count);
        Assert.True(page.TotalCount >= 11);
    }
}
