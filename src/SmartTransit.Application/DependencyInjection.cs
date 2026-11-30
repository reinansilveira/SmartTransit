using Microsoft.Extensions.DependencyInjection;
using SmartTransit.Application.Abstractions;
using SmartTransit.Application.Arrivals;
using SmartTransit.Application.Auth;
using SmartTransit.Application.Gtfs;
using SmartTransit.Application.Lines;
using SmartTransit.Application.Stops;
using SmartTransit.Application.Tracking;
using SmartTransit.Application.Vehicles;

namespace SmartTransit.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddMemoryCache();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<TrackingMetrics>();
        services.AddSingleton<IPositionQueue, PositionQueue>();
        services.AddSingleton<RealtimeFeedCheckpoint>();

        services.AddScoped<AuthService>();
        services.AddScoped<StopService>();
        services.AddScoped<LineService>();
        services.AddScoped<VehicleService>();
        services.AddScoped<TrackingService>();
        services.AddScoped<ArrivalService>();
        services.AddScoped<PositionBatchProcessor>();
        services.AddScoped<RealtimeFeedIngestion>();
        services.AddScoped<GtfsImportService>();
        return services;
    }
}
