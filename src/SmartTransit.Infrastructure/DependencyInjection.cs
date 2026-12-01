using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Tracking;
using SmartTransit.Infrastructure.Persistence;
using SmartTransit.Infrastructure.Persistence.Repositories;
using SmartTransit.Infrastructure.Security;
using SmartTransit.Infrastructure.Tracking;
using SmartTransit.Infrastructure.Tracking.Realtime;
using StackExchange.Redis;

namespace SmartTransit.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var postgres = configuration.GetConnectionString("Postgres");
        if (string.IsNullOrWhiteSpace(postgres))
            throw new InvalidOperationException("ConnectionStrings:Postgres não configurada.");
        postgres = PostgresConnectionString.Normalize(postgres);

        services.AddDbContext<SmartTransitDbContext>(options => options
            .UseNpgsql(postgres, npgsql => npgsql.UseNetTopologySuite())
            .UseSnakeCaseNamingConvention());

        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<SmartTransitDbContext>());
        services.AddScoped<IStopRepository, StopRepository>();
        services.AddScoped<ILineRepository, LineRepository>();
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
        services.AddScoped<IPositionHistory, PositionHistory>();

        var redis = configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redis))
        {
            services.AddSingleton<ILivePositionStore, InMemoryLivePositionStore>();
        }
        else
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
            {
                var redisOptions = ConfigurationOptions.Parse(redis);
                redisOptions.AbortOnConnectFail = false;
                return ConnectionMultiplexer.Connect(redisOptions);
            });
            services.AddSingleton<ILivePositionStore, RedisLivePositionStore>();
        }

        services.AddSingleton<IVehicleDirectory, VehicleDirectory>();
        services.AddOptions<TrackingOptions>().Bind(configuration.GetSection(TrackingOptions.Section));
        services.AddHostedService<PositionWriterService>();
        services.AddHostedService<HistoryRetentionService>();

        services.AddOptions<GtfsRealtimeOptions>().Bind(configuration.GetSection(GtfsRealtimeOptions.Section));
        services.AddHttpClient<IRealtimeVehicleFeed, GtfsRealtimeVehicleFeed>(http => http.Timeout = TimeSpan.FromSeconds(20));
        var realtime = configuration.GetSection(GtfsRealtimeOptions.Section).Get<GtfsRealtimeOptions>();
        if (realtime is { Enabled: true, VehiclePositionsUrl.Length: > 0 })
            services.AddHostedService<GtfsRealtimePoller>();

        services.AddOptions<JwtOptions>().Bind(configuration.GetSection(JwtOptions.Section))
            .ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();

        return services;
    }
}
