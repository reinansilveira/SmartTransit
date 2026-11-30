using Microsoft.EntityFrameworkCore;
using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Lines;
using SmartTransit.Domain.Stops;
using SmartTransit.Domain.Users;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.Infrastructure.Persistence;

public sealed class SmartTransitDbContext(DbContextOptions<SmartTransitDbContext> options)
    : DbContext(options), IUnitOfWork
{
    public DbSet<Stop> Stops => Set<Stop>();
    public DbSet<Line> Lines => Set<Line>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    internal DbSet<PositionRecord> Positions => Set<PositionRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(SmartTransitDbContext).Assembly);
    }

    Task IUnitOfWork.SaveChangesAsync(CancellationToken ct) => SaveChangesAsync(ct);

    public async Task ExecuteInTransactionAsync(Func<CancellationToken, Task> work, CancellationToken ct = default)
    {
        await using var transaction = await Database.BeginTransactionAsync(ct);
        await work(ct);
        await transaction.CommitAsync(ct);
    }
}
