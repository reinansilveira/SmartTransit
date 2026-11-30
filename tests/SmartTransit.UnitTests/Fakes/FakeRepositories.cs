using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Common;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Stops;
using SmartTransit.Domain.Tracking;
using SmartTransit.Domain.Users;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.UnitTests.Fakes;

internal sealed class FakeUnitOfWork : IUnitOfWork
{
    public int Saves { get; private set; }

    public Task SaveChangesAsync(CancellationToken ct = default)
    {
        Saves++;
        return Task.CompletedTask;
    }

    public Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default) => work(ct);
}

internal sealed class FakeStopRepository : IStopRepository
{
    private long _nextId = 1;
    public List<Stop> Items { get; } = [];

    public Stop Seed(string name, double lat, double lon) => Seed(new Stop(name, new GeoCoordinate(lat, lon)));

    public Stop Seed(Stop stop)
    {
        Add(stop);
        return stop;
    }

    public Task<Stop?> GetByIdAsync(long id, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(s => s.Id == id));

    public Task<IReadOnlyList<Stop>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Stop>>(Items.Where(s => ids.Contains(s.Id)).ToList());

    public Task<IReadOnlyList<Stop>> GetByGtfsIdsAsync(IReadOnlyCollection<string> gtfsIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Stop>>(Items.Where(s => s.GtfsId != null && gtfsIds.Contains(s.GtfsId)).ToList());

    public Task<(IReadOnlyList<Stop> Items, int Total)> ListAsync(string? search, PageRequest page, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<Stop>, int)>((Items.Skip(page.Skip).Take(page.PageSize).ToList(), Items.Count));

    public Task<IReadOnlyList<StopWithDistance>> GetNearbyAsync(GeoCoordinate center, double radiusMeters, int limit, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<StopWithDistance>>(Items
            .Select(s => new StopWithDistance(s, s.Location.DistanceTo(center)))
            .Where(s => s.DistanceMeters <= radiusMeters).OrderBy(s => s.DistanceMeters).Take(limit).ToList());

    public Func<long, bool> UsedByLine { get; set; } = _ => false;

    public Task<bool> IsUsedByAnyLineAsync(long stopId, CancellationToken ct = default) => Task.FromResult(UsedByLine(stopId));

    public void Add(Stop stop)
    {
        EntityId.With(stop, _nextId++);
        Items.Add(stop);
    }

    public void Remove(Stop stop) => Items.Remove(stop);
}

internal sealed class FakeLineRepository : ILineRepository
{
    private long _nextId = 1;
    public List<Line> Items { get; } = [];

    public Task<IReadOnlyList<LineRouteKey>> GetRouteKeysAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<LineRouteKey>>(Items.Select(l => new LineRouteKey(l.Id, l.Code, l.GtfsId)).ToList());

    public Task<Line?> GetByIdAsync(long id, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(l => l.Id == id));

    public Task<IReadOnlyList<Line>> GetByStopIdAsync(long stopId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Line>>(Items.Where(l => l.Serves(stopId)).ToList());

    public Task<IReadOnlyList<Line>> GetByGtfsIdsAsync(IReadOnlyCollection<string> gtfsIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Line>>(Items.Where(l => l.GtfsId != null && gtfsIds.Contains(l.GtfsId)).ToList());

    public Task<(IReadOnlyList<Line> Items, int Total)> ListAsync(string? search, PageRequest page, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<Line>, int)>((Items.ToList(), Items.Count));

    public Task<bool> ExistsAsync(long id, CancellationToken ct = default) => Task.FromResult(Items.Any(l => l.Id == id));

    public void Add(Line line)
    {
        EntityId.With(line, _nextId++);
        Items.Add(line);
    }

    public void Remove(Line line) => Items.Remove(line);
}

internal sealed class FakeVehicleRepository : IVehicleRepository
{
    private long _nextId = 1;
    public List<Vehicle> Items { get; } = [];

    public Task<Vehicle?> GetByIdAsync(long id, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(v => v.Id == id));

    public Task<IReadOnlyList<Vehicle>> GetByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Vehicle>>(Items.Where(v => ids.Contains(v.Id)).ToList());

    public Task<IReadOnlyList<Vehicle>> GetByExternalIdsAsync(IReadOnlyCollection<string> externalIds, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Vehicle>>(Items.Where(v => v.ExternalId != null && externalIds.Contains(v.ExternalId)).ToList());

    public Task<IReadOnlyList<Vehicle>> GetInServiceAsync(CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Vehicle>>(Items.Where(v => v.LineId != null).ToList());

    public Task<(IReadOnlyList<Vehicle> Items, int Total)> ListAsync(long? lineId, PageRequest page, CancellationToken ct = default) =>
        Task.FromResult<(IReadOnlyList<Vehicle>, int)>((Items.ToList(), Items.Count));

    public Task<bool> PrefixExistsAsync(string prefix, long? exceptId, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(v => v.Prefix == prefix && v.Id != exceptId));

    public Task<IReadOnlySet<string>> GetTakenPrefixesAsync(IReadOnlyCollection<string> prefixes, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlySet<string>>(Items.Select(v => v.Prefix).Where(prefixes.Contains).ToHashSet());

    public void Add(Vehicle vehicle)
    {
        EntityId.With(vehicle, _nextId++);
        Items.Add(vehicle);
    }

    public void Remove(Vehicle vehicle) => Items.Remove(vehicle);
}

internal sealed class FakeUserRepository : IUserRepository
{
    public List<User> Items { get; } = [];

    public Task<User?> GetByIdAsync(Guid id, CancellationToken ct = default) => Task.FromResult(Items.FirstOrDefault(u => u.Id == id));

    public Task<User?> GetByEmailAsync(string normalizedEmail, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(u => u.Email == normalizedEmail));

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken ct = default) =>
        Task.FromResult(Items.Any(u => u.Email == normalizedEmail));

    public void Add(User user) => Items.Add(user);
}

internal sealed class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    public List<RefreshToken> Items { get; } = [];

    public Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken ct = default) =>
        Task.FromResult(Items.FirstOrDefault(t => t.TokenHash == tokenHash));

    public Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken ct = default)
    {
        foreach (var token in Items.Where(t => t.UserId == userId))
            token.Revoke(now);
        return Task.CompletedTask;
    }

    public void Add(RefreshToken token) => Items.Add(token);
}

internal sealed class FakePositionHistory : IPositionHistory
{
    public List<VehiclePosition> Items { get; } = [];
    public bool Fail { get; set; }
    public double? AverageSpeed { get; set; }

    public Task AppendAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default)
    {
        if (Fail)
            throw new InvalidOperationException("banco fora do ar");
        Items.AddRange(positions);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<VehiclePosition>> GetAsync(long vehicleId, DateTimeOffset from, DateTimeOffset to, int limit, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<VehiclePosition>>(Items.Where(p => p.VehicleId == vehicleId).Take(limit).ToList());

    public Task<double?> GetAverageSpeedKmhAsync(long lineId, DateTimeOffset since, CancellationToken ct = default) =>
        Task.FromResult(AverageSpeed);

    public Task<int> DeleteOlderThanAsync(DateTimeOffset cutoff, CancellationToken ct = default) =>
        Task.FromResult(Items.RemoveAll(p => p.RecordedAt < cutoff));
}

internal sealed class FakeBroadcaster : IPositionBroadcaster
{
    public List<VehiclePosition> Sent { get; } = [];

    public Task BroadcastAsync(IReadOnlyCollection<VehiclePosition> positions, CancellationToken ct = default)
    {
        Sent.AddRange(positions);
        return Task.CompletedTask;
    }
}

internal sealed class FakeVehicleDirectory(params VehicleInfo[] vehicles) : IVehicleDirectory
{
    public List<long> Invalidated { get; } = [];

    public Task<VehicleInfo?> FindAsync(long vehicleId, CancellationToken ct = default) =>
        Task.FromResult(vehicles.FirstOrDefault(v => v.Id == vehicleId));

    public void Invalidate(long vehicleId) => Invalidated.Add(vehicleId);
}
