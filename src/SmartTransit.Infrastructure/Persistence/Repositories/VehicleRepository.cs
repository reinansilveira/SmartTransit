using Microsoft.EntityFrameworkCore;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.Infrastructure.Persistence.Repositories;

internal sealed class VehicleRepository(SmartTransitDbContext db) : IVehicleRepository
{
    public Task<Vehicle?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.Vehicles.FirstOrDefaultAsync(v => v.Id == id, ct);

    public async Task<IReadOnlyList<Vehicle>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default) =>
        ids.Count == 0 ? [] : await db.Vehicles.AsNoTracking().Where(v => ids.Contains(v.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<Vehicle>> GetByExternalIdsAsync(IReadOnlyCollection<string> externalIds,
        CancellationToken ct = default) =>
        externalIds.Count == 0
            ? []
            : await db.Vehicles.Where(v => v.ExternalId != null && externalIds.Contains(v.ExternalId)).ToListAsync(ct);

    public async Task<IReadOnlyList<Vehicle>> GetInServiceAsync(CancellationToken ct = default) =>
        await db.Vehicles.AsNoTracking().Where(v => v.LineId != null).OrderBy(v => v.Id).ToListAsync(ct);

    public async Task<(IReadOnlyList<Vehicle> Items, int Total)> ListAsync(long? lineId, PageRequest page,
        CancellationToken ct = default)
    {
        var query = db.Vehicles.AsNoTracking();
        if (lineId is not null)
            query = query.Where(v => v.LineId == lineId);

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(v => v.Prefix).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        return (items, total);
    }

    public Task<bool> PrefixExistsAsync(string prefix, long? exceptId, CancellationToken ct = default) =>
        db.Vehicles.AnyAsync(v => v.Prefix == prefix && v.Id != exceptId, ct);

    public async Task<IReadOnlySet<string>> GetTakenPrefixesAsync(IReadOnlyCollection<string> prefixes,
        CancellationToken ct = default) =>
        prefixes.Count == 0
            ? new HashSet<string>()
            : (await db.Vehicles.Where(v => prefixes.Contains(v.Prefix)).Select(v => v.Prefix).ToListAsync(ct)).ToHashSet();

    public void Add(Vehicle vehicle) => db.Vehicles.Add(vehicle);

    public void Remove(Vehicle vehicle) => db.Vehicles.Remove(vehicle);
}
