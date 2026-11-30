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

    /// <summary>Pasta de um feed GTFS importado na primeira execução, quando o banco está vazio.</summary>
    public string? GtfsDirectory { get; set; }

    public int VehiclesPerLine { get; set; }
}

/// <summary>Aplica migrations e cria dados de demonstração. Ligado por configuração (desligado em produção).</summary>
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
}
