using SmartTransit.Application.Abstractions;
using SmartTransit.Domain.Geo;
using SmartTransit.Domain.Tracking;

namespace SmartTransit.Api.Simulation;

public sealed class SimulatorOptions
{
    public const string Section = "Simulator";

    public bool Enabled { get; set; }
    public TimeSpan Interval { get; set; } = TimeSpan.FromSeconds(2);
}

/// <summary>
/// Move os ônibus cadastrados pelo itinerário das suas linhas e publica as posições na mesma fila
/// usada pela API. Serve para ver o mapa e a previsão de chegada funcionando sem GPS de verdade.
/// </summary>
internal sealed class FleetSimulator(
    IServiceScopeFactory scopeFactory,
    IPositionQueue queue,
    TimeProvider clock,
    Microsoft.Extensions.Options.IOptions<SimulatorOptions> options,
    ILogger<FleetSimulator> logger) : BackgroundService
{
    private static readonly TimeSpan ReloadEvery = TimeSpan.FromSeconds(30);

    private readonly Dictionary<long, SimulatedBus> _buses = [];
    private readonly Random _random = new(42);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.Interval;
        var lastReload = DateTimeOffset.MinValue;
        using var timer = new PeriodicTimer(interval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                if (clock.GetUtcNow() - lastReload > ReloadEvery)
                {
                    await ReloadAsync(stoppingToken);
                    lastReload = clock.GetUtcNow();
                }

                var now = clock.GetUtcNow();
                foreach (var bus in _buses.Values)
                {
                    var (location, heading, speed) = bus.Advance(interval, _random);
                    queue.TryEnqueue(VehiclePosition.Create(bus.VehicleId, bus.LineId, location, speed, heading, now, now));
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Falha no simulador de frota");
            }
        }
    }

    private async Task ReloadAsync(CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var vehicles = await scope.ServiceProvider.GetRequiredService<IVehicleRepository>().GetInServiceAsync(ct);
        var lines = scope.ServiceProvider.GetRequiredService<ILineRepository>();
        var stops = scope.ServiceProvider.GetRequiredService<IStopRepository>();

        var routes = new Dictionary<long, IReadOnlyList<GeoCoordinate>>();
        foreach (var lineId in vehicles.Select(v => v.LineId!.Value).Distinct())
        {
            var line = await lines.GetByIdAsync(lineId, ct);
            if (line is null)
                continue;
            var byId = (await stops.GetByIdsAsync(line.Stops.Select(s => s.StopId).ToList(), ct)).ToDictionary(s => s.Id);
            routes[lineId] = line.Stops.Where(s => byId.ContainsKey(s.StopId)).Select(s => byId[s.StopId].Location).ToList();
        }

        var active = new HashSet<long>();
        foreach (var vehicle in vehicles)
        {
            if (!routes.TryGetValue(vehicle.LineId!.Value, out var route) || route.Count < 2)
                continue;

            active.Add(vehicle.Id);
            if (!_buses.TryGetValue(vehicle.Id, out var bus) || bus.LineId != vehicle.LineId)
                _buses[vehicle.Id] = new SimulatedBus(vehicle.Id, vehicle.LineId.Value, route, _random);
        }

        foreach (var removed in _buses.Keys.Where(id => !active.Contains(id)).ToList())
            _buses.Remove(removed);
    }

    private sealed class SimulatedBus
    {
        private readonly IReadOnlyList<GeoCoordinate> _route;
        private readonly double[] _cumulative;
        private readonly double _baseSpeedKmh;
        private double _traveled;

        public SimulatedBus(long vehicleId, long lineId, IReadOnlyList<GeoCoordinate> route, Random random)
        {
            VehicleId = vehicleId;
            LineId = lineId;
            _route = route;
            _cumulative = new double[route.Count];
            for (var i = 1; i < route.Count; i++)
                _cumulative[i] = _cumulative[i - 1] + route[i - 1].DistanceTo(route[i]);

            _baseSpeedKmh = 18 + random.NextDouble() * 14;
            _traveled = random.NextDouble() * _cumulative[^1]; // espalha os ônibus pelo trajeto
        }

        public long VehicleId { get; }
        public long LineId { get; }

        public (GeoCoordinate Location, double Heading, double SpeedKmh) Advance(TimeSpan elapsed, Random random)
        {
            var speed = Math.Max(0, _baseSpeedKmh + (random.NextDouble() - 0.5) * 8);
            _traveled += speed / 3.6 * elapsed.TotalSeconds;
            if (_traveled >= _cumulative[^1])
                _traveled = 0; // fim da linha: volta ao ponto inicial

            var segment = Math.Max(0, Array.FindLastIndex(_cumulative, d => d <= _traveled));
            segment = Math.Min(segment, _route.Count - 2);
            var length = _cumulative[segment + 1] - _cumulative[segment];
            var t = length == 0 ? 0 : (_traveled - _cumulative[segment]) / length;

            var a = _route[segment];
            var b = _route[segment + 1];
            var location = new GeoCoordinate(a.Latitude + (b.Latitude - a.Latitude) * t, a.Longitude + (b.Longitude - a.Longitude) * t);
            return (location, Bearing(a, b), Math.Round(speed, 1));
        }

        private static double Bearing(GeoCoordinate from, GeoCoordinate to)
        {
            var lat1 = from.Latitude * Math.PI / 180;
            var lat2 = to.Latitude * Math.PI / 180;
            var dLon = (to.Longitude - from.Longitude) * Math.PI / 180;
            var y = Math.Sin(dLon) * Math.Cos(lat2);
            var x = Math.Cos(lat1) * Math.Sin(lat2) - Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(dLon);
            return Math.Round((Math.Atan2(y, x) * 180 / Math.PI + 360) % 360, 1) % 360;
        }
    }
}
