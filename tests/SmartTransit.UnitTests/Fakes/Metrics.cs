using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using SmartTransit.Application.Tracking;

namespace SmartTransit.UnitTests.Fakes;

internal static class Metrics
{
    public static TrackingMetrics Create() =>
        new(new ServiceCollection().AddMetrics().BuildServiceProvider().GetRequiredService<IMeterFactory>());
}
