using SmartTransit.Application.Common;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Stops;
using SmartTransit.Domain.Users;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.Application.Abstractions;

public interface IUnitOfWork
{
    Task SaveChangesAsync(CancellationToken ct = default);

    Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default);
}

public sealed record StopWithDistance(Stop Stop, double DistanceMeters);

public interface IStopRepository
{
    Task<Stop?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<Stop>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);
    Task<IReadOnlyList<Stop>> GetByGtfsIdsAsync(IReadOnlyCollection<string> gtfsIds, CancellationToken ct = default);
    Task<(IReadOnlyList<Stop> Items, int Total)> ListAsync(string? search, PageRequest page, CancellationToken ct = default);

    Task<IReadOnlyList<StopWithDistance>> GetNearbyAsync(GeoCoordinate center, double radiusMeters, int limit, CancellationToken ct = default);

    Task<bool> IsUsedByAnyLineAsync(long stopId, CancellationToken ct = default);
    void Add(Stop stop);
    void Remove(Stop stop);
}

public sealed record LineRouteKey(long Id, string Code, string? GtfsId);

public interface ILineRepository
{
    Task<IReadOnlyList<LineRouteKey>> GetRouteKeysAsync(CancellationToken ct = default);
    Task<Line?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<Line>> GetByStopIdAsync(long stopId, CancellationToken ct = default);
    Task<IReadOnlyList<Line>> GetByGtfsIdsAsync(IReadOnlyCollection<string> gtfsIds, CancellationToken ct = default);
    Task<(IReadOnlyList<Line> Items, int Total)> ListAsync(string? search, PageRequest page, CancellationToken ct = default);
    Task<bool> ExistsAsync(long id, CancellationToken ct = default);
    void Add(Line line);
    void Remove(Line line);
}

public interface IVehicleRepository
{
    Task<Vehicle?> GetByIdAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<Vehicle>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default);
    Task<IReadOnlyList<Vehicle>> GetInServiceAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Vehicle>> GetByExternalIdsAsync(IReadOnlyCollection<string> externalIds, CancellationToken ct = default);
    Task<(IReadOnlyList<Vehicle> Items, int Total)> ListAsync(long? lineId, PageRequest page, CancellationToken ct = default);
    Task<bool> PrefixExistsAsync(string prefix, long? exceptId, CancellationToken ct = default);
    Task<IReadOnlySet<string>> GetTakenPrefixesAsync(IReadOnlyCollection<string> prefixes, CancellationToken ct = default);
    void Add(Vehicle vehicle);
    void Remove(Vehicle vehicle);
}

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default);
    Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default);
    void Add(User user);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default);
    Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default);
    void Add(RefreshToken token);
}
