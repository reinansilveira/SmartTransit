using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Lines;
using SmartTransit.Application.Tracking;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.IntegrationTests;

[Collection(ApiCollection.Name)]
public class RealtimeFeedTests(ApiFactory api)
{
    private async Task<RealtimeIngestResult> IngestAsync(params RealtimeVehicleReading[] readings)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<RealtimeFeedIngestion>().IngestAsync(readings);
    }

    [Fact]
    public async Task Onibus_do_feed_aparece_ao_vivo_ligado_a_linha()
    {
        var admin = await api.CreateAdminClientAsync();
        var line = await admin.CreateLineAsync();
        var externalId = TestData.Unique("RT");

        var result = await IngestAsync(new RealtimeVehicleReading(externalId, line.Code, -19.92, -43.94, 30, 90, DateTimeOffset.UtcNow));
        var again = await IngestAsync(new RealtimeVehicleReading(externalId, line.Code, -19.921, -43.94, 30, 90, DateTimeOffset.UtcNow.AddSeconds(1)));

        var live = await TestData.EventuallyAsync(async () =>
        {
            var all = await api.CreateClient().GetFromJsonAsync<List<LivePositionResponse>>("/api/vehicles/live");
            return all?.FirstOrDefault(p => p.LineId == line.Id && Math.Abs(p.Latitude - -19.921) < 1e-6);
        });
        var vehicles = await admin.GetFromJsonAsync<SmartTransit.Application.Common.PagedResult<SmartTransit.Application.Vehicles.VehicleResponse>>(
            $"/api/lines/{line.Id}/vehicles");

        Assert.Equal((1, 1), (result.VehiclesCreated, result.Enqueued));
        Assert.Equal(0, again.VehiclesCreated);
        Assert.Equal(line.Id, live.LineId);
        Assert.Equal(externalId.ToUpperInvariant(), Assert.Single(vehicles!.Items).Prefix);
    }

    [Fact]
    public async Task Limpeza_apaga_so_o_historico_antigo()
    {
        var admin = await api.CreateAdminClientAsync();
        var vehicle = await admin.CreateVehicleAsync(lineId: null);
        var now = DateTimeOffset.UtcNow;

        await using var scope = api.Services.CreateAsyncScope();
        var history = scope.ServiceProvider.GetRequiredService<IPositionHistory>();
        await history.AppendAsync(
        [
            VehiclePosition.Create(vehicle.Id, null, new GeoCoordinate(-10.9, -37.0), 10, null, now.AddHours(-20), now),
            VehiclePosition.Create(vehicle.Id, null, new GeoCoordinate(-10.9, -37.0), 10, null, now.AddMinutes(-5), now),
        ]);

        var deleted = await history.DeleteOlderThanAsync(now.AddHours(-1));
        var remaining = await history.GetAsync(vehicle.Id, now.AddDays(-1), now, 10);

        Assert.True(deleted >= 1);
        Assert.Single(remaining);
    }
}
