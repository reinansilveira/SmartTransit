using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using SmartTransit.Application.Abstractions;

namespace SmartTransit.Infrastructure.Tracking;

internal sealed class VehicleDirectory(IMemoryCache cache, IServiceScopeFactory scopeFactory) : IVehicleDirectory
{
    private static readonly TimeSpan FoundTtl = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan MissingTtl = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<long, Lazy<Task<VehicleInfo?>>> _loading = new();

    public async Task<VehicleInfo?> FindAsync(long vehicleId, CancellationToken ct = default)
    {
        if (cache.TryGetValue(Key(vehicleId), out VehicleInfo? cached))
            return cached;

        var load = _loading.GetOrAdd(vehicleId, id => new Lazy<Task<VehicleInfo?>>(() => LoadAsync(id)));
        try
        {
            return await load.Value.WaitAsync(ct);
        }
        finally
        {
            if (load.Value.IsCompleted)
                _loading.TryRemove(new KeyValuePair<long, Lazy<Task<VehicleInfo?>>>(vehicleId, load));
        }
    }

    public void Invalidate(long vehicleId)
    {
        _loading.TryRemove(vehicleId, out _);
        cache.Remove(Key(vehicleId));
    }

    private async Task<VehicleInfo?> LoadAsync(long vehicleId)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var vehicle = await scope.ServiceProvider.GetRequiredService<IVehicleRepository>().GetByIdAsync(vehicleId);
        var info = vehicle is null ? null : new VehicleInfo(vehicle.Id, vehicle.Prefix, vehicle.LineId);
        cache.Set(Key(vehicleId), info, info is null ? MissingTtl : FoundTtl);
        return info;
    }

    private static string Key(long vehicleId) => $"vehicle-dir:{vehicleId}";
}
