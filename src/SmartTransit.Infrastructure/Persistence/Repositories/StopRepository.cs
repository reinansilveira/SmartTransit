using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Stops;
using SmartTransit.Infrastructure.Persistence.Configurations;

namespace SmartTransit.Infrastructure.Persistence.Repositories;

internal sealed class StopRepository(SmartTransitDbContext db) : IStopRepository
{
    public Task<Stop?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.Stops.FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyList<Stop>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default) =>
        ids.Count == 0 ? [] : await db.Stops.Where(s => ids.Contains(s.Id)).ToListAsync(ct);

    public async Task<IReadOnlyList<Stop>> GetByGtfsIdsAsync(IReadOnlyCollection<string> gtfsIds, CancellationToken ct = default) =>
        await db.Stops.Where(s => s.GtfsId != null && gtfsIds.Contains(s.GtfsId)).ToListAsync(ct);

    public async Task<(IReadOnlyList<Stop> Items, int Total)> ListAsync(string? search, PageRequest page,
        CancellationToken ct = default)
    {
        var query = db.Stops.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(s => EF.Functions.ILike(s.Name, $"%{search.Trim()}%") || s.Code == search.Trim());

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(s => s.Name).ThenBy(s => s.Id).Skip(page.Skip).Take(page.PageSize).ToListAsync(ct);
        return (items, total);
    }

    public async Task<IReadOnlyList<StopWithDistance>> GetNearbyAsync(GeoCoordinate center, double radiusMeters,
        int limit, CancellationToken ct = default)
    {
        var point = new Point(center.Longitude, center.Latitude) { SRID = 4326 };

        // ST_DWithin em geography usa o índice GiST e mede em metros sobre o elipsoide.
        var rows = await db.Stops.AsNoTracking()
            .Where(s => EF.Property<Point>(s, StopConfiguration.LocationProperty).IsWithinDistance(point, radiusMeters))
            .Select(s => new { Stop = s, Distance = EF.Property<Point>(s, StopConfiguration.LocationProperty).Distance(point) })
            .OrderBy(x => x.Distance)
            .Take(limit)
            .ToListAsync(ct);

        return rows.Select(r => new StopWithDistance(r.Stop, r.Distance)).ToList();
    }

    public Task<bool> IsUsedByAnyLineAsync(long stopId, CancellationToken ct = default) =>
        db.Lines.AnyAsync(l => l.Stops.Any(s => s.StopId == stopId), ct);

    public void Add(Stop stop) => db.Stops.Add(stop);

    public void Remove(Stop stop) => db.Stops.Remove(stop);
}
