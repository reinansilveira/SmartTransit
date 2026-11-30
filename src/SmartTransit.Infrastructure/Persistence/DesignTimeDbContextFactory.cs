using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace SmartTransit.Infrastructure.Persistence;

internal sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<SmartTransitDbContext>
{
    public SmartTransitDbContext CreateDbContext(string[] args) =>
        new(new DbContextOptionsBuilder<SmartTransitDbContext>()
            .UseNpgsql("Host=localhost;Database=smarttransit", npgsql => npgsql.UseNetTopologySuite())
            .UseSnakeCaseNamingConvention()
            .Options);
}
