using Microsoft.EntityFrameworkCore;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Lines;

namespace SmartTransit.Infrastructure.Persistence.Repositories;

internal sealed class LineRepository(SmartTransitDbContext db) : ILineRepository
{
    public async Task<IReadOnlyList<LineRouteKey>> GetRouteKeysAsync(CancellationToken ct = default) =>
        await db.Lines.AsNoTracking().IgnoreAutoIncludes()
            .Select(l => new LineRouteKey(l.Id, l.Code, l.GtfsId))
            .ToListAsync(ct);

    public Task<Line?> GetByIdAsync(long id, CancellationToken ct = default) =>
        db.Lines.FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task<IReadOnlyList<Line>> GetByStopIdAsync(long stopId, CancellationToken ct = default) =>
        await db.Lines.AsNoTracking().Where(l => l.Stops.Any(s => s.StopId == stopId)).OrderBy(l => l.Code).ToListAsync(ct);

    public async Task<IReadOnlyList<Line>> GetByGtfsIdsAsync(IReadOnlyCollection<string> gtfsIds, CancellationToken ct = default) =>
        await db.Lines.Where(l => l.GtfsId != null && gtfsIds.Contains(l.GtfsId)).ToListAsync(ct);

    public async Task<(IReadOnlyList<Line> Items, int Total)> ListAsync(string? search, PageRequest page,
        CancellationToken ct = default)
    {
        var query = db.Lines.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(l => l.Code == search.Trim() || EF.Functions.ILike(l.Name, $"%{search.Trim()}%"));

        var total = await query.CountAsync(ct);
        var items = await query.OrderBy(l => l.Code).ThenBy(l => l.Id).Skip(page.Skip).Take(page.PageSize)
            .AsSplitQuery().ToListAsync(ct);
        return (items, total);
    }

    public Task<bool> ExistsAsync(long id, CancellationToken ct = default) => db.Lines.AnyAsync(l => l.Id == id, ct);

    public void Add(Line line) => db.Lines.Add(line);

    public void Remove(Line line) => db.Lines.Remove(line);
}
