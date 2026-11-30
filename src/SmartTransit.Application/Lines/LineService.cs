using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Lines;

namespace SmartTransit.Application.Lines;

public sealed class LineService(ILineRepository lines, IStopRepository stops, IUnitOfWork unitOfWork)
{
    public async Task<LineResponse> GetAsync(long id, CancellationToken ct = default) =>
        await ToResponseAsync(await FindAsync(id, ct), ct);

    public async Task<PagedResult<LineSummaryResponse>> ListAsync(string? search, PageRequest page, CancellationToken ct = default)
    {
        var (items, total) = await lines.ListAsync(search, page, ct);
        return new PagedResult<LineSummaryResponse>(items.Select(LineSummaryResponse.From).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<LineResponse> CreateAsync(CreateLineRequest request, CancellationToken ct = default)
    {
        var line = new Line(request.Code, request.Name, request.Color);
        var stopIds = request.StopIds ?? [];
        await EnsureStopsExistAsync(stopIds, ct);
        line.SetStops(stopIds);

        lines.Add(line);
        await unitOfWork.SaveChangesAsync(ct);
        return await ToResponseAsync(line, ct);
    }

    public async Task<LineResponse> UpdateAsync(long id, UpdateLineRequest request, CancellationToken ct = default)
    {
        var line = await FindAsync(id, ct);
        line.Update(request.Code, request.Name, request.Color);
        await unitOfWork.SaveChangesAsync(ct);
        return await ToResponseAsync(line, ct);
    }

    public async Task<LineResponse> SetStopsAsync(long id, SetLineStopsRequest request, CancellationToken ct = default)
    {
        var line = await FindAsync(id, ct);
        await EnsureStopsExistAsync(request.StopIds, ct);
        line.SetStops(request.StopIds);
        await unitOfWork.SaveChangesAsync(ct);
        return await ToResponseAsync(line, ct);
    }

    public async Task<LineResponse> AddStopAsync(long id, AddLineStopRequest request, CancellationToken ct = default)
    {
        var line = await FindAsync(id, ct);
        await EnsureStopsExistAsync([request.StopId], ct);
        if (line.Serves(request.StopId))
            throw new ConflictException($"A parada {request.StopId} já faz parte da linha.");

        line.AddStop(request.StopId, request.Position);
        await unitOfWork.SaveChangesAsync(ct);
        return await ToResponseAsync(line, ct);
    }

    public async Task<LineResponse> RemoveStopAsync(long id, long stopId, CancellationToken ct = default)
    {
        var line = await FindAsync(id, ct);
        if (!line.Serves(stopId))
            throw new NotFoundException("Parada na linha", stopId);

        line.RemoveStop(stopId);
        await unitOfWork.SaveChangesAsync(ct);
        return await ToResponseAsync(line, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var line = await FindAsync(id, ct);
        lines.Remove(line);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task EnsureStopsExistAsync(IReadOnlyCollection<long> stopIds, CancellationToken ct)
    {
        if (stopIds.Count == 0)
            return;

        var found = (await stops.GetByIdsAsync(stopIds.Distinct().ToList(), ct)).Select(s => s.Id).ToHashSet();
        var missing = stopIds.Where(id => !found.Contains(id)).Distinct().ToList();
        if (missing.Count > 0)
            throw new NotFoundException("Parada", string.Join(", ", missing));
    }

    private async Task<Line> FindAsync(long id, CancellationToken ct) =>
        await lines.GetByIdAsync(id, ct) ?? throw new NotFoundException("Linha", id);

    private async Task<LineResponse> ToResponseAsync(Line line, CancellationToken ct)
    {
        var lineStops = await stops.GetByIdsAsync(line.Stops.Select(s => s.StopId).ToList(), ct);
        return LineResponse.From(line, lineStops.ToDictionary(s => s.Id));
    }
}
