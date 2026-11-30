using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using SmartTransit.Application.Auth;
using SmartTransit.Application.Tracking;

namespace SmartTransit.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ProtectionTests(ApiFactory api)
{
    private static async Task<HttpClient> AdminAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
        var tokens = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return client;
    }

    [Fact]
    public async Task Fila_cheia_recusa_o_excedente_e_pede_para_reenviar()
    {
        var vehicle = await (await api.CreateAdminClientAsync()).CreateVehicleAsync(lineId: null);
        await using var tinyQueue = api.WithWebHostBuilder(b => b.UseSetting("Tracking:QueueCapacity", "1"));
        var admin = await AdminAsync(tinyQueue.CreateClient());

        var positions = Enumerable.Range(0, PositionBatchRequest.MaxItems)
            .Select(i => new PositionReportRequest(vehicle.Id, -10.9, -37.0, 20, RecordedAt: DateTimeOffset.UtcNow.AddMilliseconds(-i)))
            .ToList();
        var response = await admin.PostAsJsonAsync("/api/positions/batch", new PositionBatchRequest(positions));

        if (response.StatusCode == HttpStatusCode.ServiceUnavailable)
        {
            Assert.Equal("1", response.Headers.GetValues("Retry-After").Single());
            return;
        }

        var result = await response.Content.ReadFromJsonAsync<IngestResult>();
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.Equal("1", response.Headers.GetValues("Retry-After").Single());
        Assert.Contains(result!.Rejected, r => r.Reason == TrackingService.QueueFullReason);
        Assert.Equal(PositionBatchRequest.MaxItems, result.Accepted + result.Rejected.Count);
    }

    [Fact]
    public async Task Rotas_publicas_tem_limite_por_cliente_incluindo_o_login_mas_a_operacao_nao()
    {
        await using var limited = api.WithWebHostBuilder(b => b.UseSetting("RateLimiting:PermitsPerMinute", "3"));
        var anonymous = limited.CreateClient();
        var admin = await AdminAsync(limited.CreateClient());

        var anonymousStatus = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            anonymousStatus.Add((await anonymous.GetAsync("/api/stops?pageSize=1")).StatusCode);

        var adminStatus = new List<HttpStatusCode>();
        for (var i = 0; i < 6; i++)
            adminStatus.Add((await admin.GetAsync("/api/stops?pageSize=1")).StatusCode);

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests], anonymousStatus);
        Assert.All(adminStatus, s => Assert.Equal(HttpStatusCode.OK, s));
    }
}
