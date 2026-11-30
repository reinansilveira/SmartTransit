using Microsoft.EntityFrameworkCore;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Auth;
using SmartTransit.Application.Gtfs;
using SmartTransit.Domain.Users;
using SmartTransit.Domain.Vehicles;
using SmartTransit.Infrastructure.Persistence;

namespace SmartTransit.Api.Infrastructure;

public sealed class SeedOptions
{
    public const string Section = "Seed";

    public bool ApplyMigrations { get; set; }
    public string? AdminEmail { get; set; }
    public string? AdminPassword { get; set; }

    public string? GtfsDirectory { get; set; }

    public Uri? GtfsUrl { get; set; }

    public int VehiclesPerLine { get; set; }
}

internal static class DatabaseInitializer
{
    public static async Task InitializeAsync(WebApplication app)
    {
        var options = app.Configuration.GetSection(SeedOptions.Section).Get<SeedOptions>() ?? new SeedOptions();
        await using var scope = app.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseInitializer));
        var db = services.GetRequiredService<SmartTransitDbContext>();

        if (options.ApplyMigrations)
        {
            logger.LogInformation("Aplicando migrations");
            await db.Database.MigrateAsync();
        }

        if (!string.IsNullOrWhiteSpace(options.AdminEmail) && !string.IsNullOrWhiteSpace(options.AdminPassword) &&
            !await db.Users.AnyAsync(u => u.Role == UserRole.Admin))
        {
            await services.GetRequiredService<AuthService>().CreateUserAsync(
                new CreateUserRequest("Administrador", options.AdminEmail, options.AdminPassword, UserRole.Admin));
            logger.LogInformation("Usuário administrador {Email} criado", options.AdminEmail);
        }

        if (!string.IsNullOrWhiteSpace(options.GtfsDirectory) && !await db.Stops.AnyAsync())
        {
            var path = Path.GetFullPath(options.GtfsDirectory, app.Environment.ContentRootPath);
            using var source = GtfsFeedSource.FromDirectory(path);
            await services.GetRequiredService<GtfsImportService>().ImportAsync(source);
        }

        if (options.GtfsUrl is not null && !await db.Stops.AnyAsync())
            await ImportFromUrlAsync(options.GtfsUrl, services, logger);

        if (options.VehiclesPerLine > 0 && !await db.Vehicles.AnyAsync())
        {
            foreach (var line in await db.Lines.AsNoTracking().ToListAsync())
            {
                for (var i = 1; i <= options.VehiclesPerLine; i++)
                    db.Vehicles.Add(new Vehicle($"{line.Code}-{i:00}", "Ônibus urbano (simulado)", line.Id));
            }
            await services.GetRequiredService<IUnitOfWork>().SaveChangesAsync();
            logger.LogInformation("Frota de demonstração criada");
        }
    }

    private static async Task ImportFromUrlAsync(Uri url, IServiceProvider services, ILogger logger)
    {
        logger.LogInformation("Baixando o feed GTFS de {Url}", url.GetLeftPart(UriPartial.Path));
        var file = Path.GetTempFileName();
        try
        {
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) })
            await using (var download = await http.GetStreamAsync(url))
            await using (var target = File.Create(file))
                await download.CopyToAsync(target);

            await using var zip = File.OpenRead(file);
            using var source = GtfsFeedSource.FromZip(zip);
            await services.GetRequiredService<GtfsImportService>().ImportAsync(source);
        }
        finally
        {
            File.Delete(file);
        }
    }
}
