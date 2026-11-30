using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using SmartTransit.Application.Abstractions;

namespace SmartTransit.Infrastructure.Tracking;

/// <summary>
/// Evita uma consulta ao banco por posição recebida. Veículos inexistentes também ficam em cache
/// (por menos tempo) para um equipamento mal configurado não martelar o banco.
/// </summary>
internal sealed class VehicleDirectory(IMemoryCache cache, IServiceScopeFactory scopeFactory) : IVehicleDirectory
{
    private static readonly TimeSpan FoundTtl = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MissingTtl = TimeSpan.FromSeconds(10);

    public async Task<VehicleInfo?> FindAsync(long vehicleId, CancellationToken ct = default)
    {
        if (cache.TryGetValue(Key(vehicleId), out VehicleInfo? cached))
            return cached;

        await using var scope = scopeFactory.CreateAsyncScope();
        var vehicle = await scope.ServiceProvider.GetRequiredService<IVehicleRepository>().GetByIdAsync(vehicleId, ct);
        var info = vehicle is null ? null : new VehicleInfo(vehicle.Id, vehicle.Prefix, vehicle.LineId);
        cache.Set(Key(vehicleId), info, info is null ? MissingTtl : FoundTtl);
        return info;
    }

    public void Invalidate(long vehicleId) => cache.Remove(Key(vehicleId));

    private static string Key(long vehicleId) => $"vehicle-dir:{vehicleId}";
}
