using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Vehicles;
using SmartTransit.Infrastructure.Tracking;
using SmartTransit.UnitTests.Fakes;

namespace SmartTransit.UnitTests.Application;

public class VehicleDirectoryTests
{
    private sealed class SlowVehicleRepository : IVehicleRepository
    {
        public int Queries;
        public Vehicle Vehicle { get; } = EntityId.With(new Vehicle("101-01", "Ônibus", 7), 1);

        public async Task<Vehicle?> GetByIdAsync(long id, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Queries);
            await Task.Delay(50, ct);
            return id == Vehicle.Id ? Vehicle : null;
        }

        public Task<IReadOnlyList<Vehicle>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Vehicle>> GetInServiceAsync(CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlyList<Vehicle>> GetByExternalIdsAsync(IReadOnlyCollection<string> externalIds, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<(IReadOnlyList<Vehicle> Items, int Total)> ListAsync(long? lineId, PageRequest page, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<bool> PrefixExistsAsync(string prefix, long? exceptId, CancellationToken ct = default) => throw new NotSupportedException();
        public Task<IReadOnlySet<string>> GetTakenPrefixesAsync(IReadOnlyCollection<string> prefixes, CancellationToken ct = default) => throw new NotSupportedException();
        public void Add(Vehicle vehicle) => throw new NotSupportedException();
        public void Remove(Vehicle vehicle) => throw new NotSupportedException();
    }

    private readonly SlowVehicleRepository _repository = new();
    private readonly VehicleDirectory _directory;

    public VehicleDirectoryTests()
    {
        var services = new ServiceCollection().AddScoped<IVehicleRepository>(_ => _repository).BuildServiceProvider();
        _directory = new VehicleDirectory(new MemoryCache(new MemoryCacheOptions()), services.GetRequiredService<IServiceScopeFactory>());
    }

    [Fact]
    public async Task Requisicoes_simultaneas_do_mesmo_veiculo_fazem_uma_consulta_so()
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 200).Select(_ => _directory.FindAsync(1)));

        Assert.Equal(1, _repository.Queries);
        Assert.All(results, r => Assert.Equal(7, r!.LineId));
    }

    [Fact]
    public async Task Veiculo_inexistente_tambem_fica_em_cache_e_invalidar_forca_nova_consulta()
    {
        Assert.Null(await _directory.FindAsync(99));
        Assert.Null(await _directory.FindAsync(99));
        Assert.Equal(1, _repository.Queries);

        await _directory.FindAsync(1);
        _directory.Invalidate(1);
        await _directory.FindAsync(1);

        Assert.Equal(3, _repository.Queries);
    }
}
