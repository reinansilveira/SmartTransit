using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Application.Lines;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Stops;

namespace SmartTransit.Application.Stops;

public sealed class StopService(IStopRepository stops, ILineRepository lines, IUnitOfWork unitOfWork)
{
    public const double MaxNearbyRadiusMeters = 5_000;

    public async Task<StopResponse> GetAsync(long id, CancellationToken ct = default) =>
        StopResponse.From(await FindAsync(id, ct));

    public async Task<PagedResult<StopResponse>> ListAsync(string? search, PageRequest page, CancellationToken ct = default)
    {
        var (items, total) = await stops.ListAsync(search, page, ct);
        return new PagedResult<StopResponse>(items.Select(StopResponse.From).ToList(), page.Page, page.PageSize, total);
    }

    public async Task<IReadOnlyList<NearbyStopResponse>> GetNearbyAsync(double latitude, double longitude,
        double radiusMeters, int limit, CancellationToken ct = default)
    {
        var center = new GeoCoordinate(latitude, longitude);
        var radius = Math.Clamp(radiusMeters, 1, MaxNearbyRadiusMeters);
        var found = await stops.GetNearbyAsync(center, radius, Math.Clamp(limit, 1, 100), ct);
        return found
            .Select(f => new NearbyStopResponse(f.Stop.Id, f.Stop.Name, f.Stop.Code, f.Stop.Latitude,
                f.Stop.Longitude, Math.Round(f.DistanceMeters, 1)))
            .ToList();
    }

    public async Task<IReadOnlyList<LineSummaryResponse>> GetLinesAsync(long stopId, CancellationToken ct = default)
    {
        await FindAsync(stopId, ct);
        var served = await lines.GetByStopIdAsync(stopId, ct);
        return served.Select(LineSummaryResponse.From).ToList();
    }

    public async Task<StopResponse> CreateAsync(StopRequest request, CancellationToken ct = default)
    {
        var stop = new Stop(request.Name, new GeoCoordinate(request.Latitude, request.Longitude), request.Code);
        stops.Add(stop);
        await unitOfWork.SaveChangesAsync(ct);
        return StopResponse.From(stop);
    }

    public async Task<StopResponse> UpdateAsync(long id, StopRequest request, CancellationToken ct = default)
    {
        var stop = await FindAsync(id, ct);
        stop.Update(request.Name, new GeoCoordinate(request.Latitude, request.Longitude), request.Code);
        await unitOfWork.SaveChangesAsync(ct);
        return StopResponse.From(stop);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var stop = await FindAsync(id, ct);
        if (await stops.IsUsedByAnyLineAsync(id, ct))
            throw new ConflictException("A parada faz parte do itinerário de uma ou mais linhas. Remova-a das linhas antes.");

        stops.Remove(stop);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<Stop> FindAsync(long id, CancellationToken ct) =>
        await stops.GetByIdAsync(id, ct) ?? throw new NotFoundException("Parada", id);
}
