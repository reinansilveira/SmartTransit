using System.Net;
using System.Net.Http.Json;
using SmartTransit.Application.Lines;
using SmartTransit.Application.Stops;
using SmartTransit.Application.Vehicles;

namespace SmartTransit.IntegrationTests;

internal static class TestData
{
    private static int _sequence;

    public static string Unique(string prefix) => $"{prefix}-{Interlocked.Increment(ref _sequence)}-{Guid.NewGuid():N}"[..20];

    public static async Task<StopResponse> CreateStopAsync(this HttpClient admin, double lat, double lon, string? name = null)
    {
        var response = await admin.PostAsJsonAsync("/api/stops", new StopRequest(name ?? Unique("Parada"), lat, lon));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<StopResponse>())!;
    }

    public static async Task<LineResponse> CreateLineAsync(this HttpClient admin, params long[] stopIds)
    {
        var response = await admin.PostAsJsonAsync("/api/lines", new CreateLineRequest(Unique("L"), "Linha de teste", "00AA00", stopIds));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<LineResponse>())!;
    }

    public static async Task<VehicleResponse> CreateVehicleAsync(this HttpClient admin, long? lineId)
    {
        var response = await admin.PostAsJsonAsync("/api/vehicles", new VehicleRequest(Unique("V"), "Teste", lineId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<VehicleResponse>())!;
    }

    /// <summary>A gravação é assíncrona (fila + lote); espera a condição ficar verdadeira.</summary>
    public static async Task<T> EventuallyAsync<T>(Func<Task<T?>> probe, TimeSpan? timeout = null) where T : class
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < deadline)
        {
            if (await probe() is { } result)
                return result;
            await Task.Delay(50);
        }
        throw new TimeoutException("Condição não satisfeita a tempo.");
    }
}
