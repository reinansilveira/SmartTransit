using SmartTransit.Domain.Geo;

namespace SmartTransit.Domain.Tracking;

public sealed record EtaEstimate(double DistanceMeters, TimeSpan TravelTime, int StopsAway);

/// <summary>
/// Estima a chegada de um veículo a uma parada do itinerário.
/// O trajeto é aproximado por segmentos retos entre paradas consecutivas.
/// </summary>
public static class EtaCalculator
{
    public const double DefaultSpeedKmh = 20;
    public const double MinSpeedKmh = 5;

    /// <summary>Acima disso o veículo é considerado fora do itinerário e não há previsão.</summary>
    public const double MaxOffRouteMeters = 400;

    /// <summary>Raio em que o veículo é considerado parado na própria parada.</summary>
    public const double AtStopMeters = 30;

    /// <returns>Nulo quando o veículo já passou da parada ou está longe do itinerário.</returns>
    public static EtaEstimate? Estimate(IReadOnlyList<GeoCoordinate> route, GeoCoordinate vehicle, int targetIndex,
        double? averageSpeedKmh)
    {
        if (route.Count == 0 || targetIndex < 0 || targetIndex >= route.Count)
            return null;

        if (vehicle.DistanceTo(route[targetIndex]) <= AtStopMeters)
            return Build(0, 0, averageSpeedKmh);

        if (route.Count == 1)
            return null;

        var (segment, fraction, offRoute) = ProjectOnRoute(route, vehicle);
        if (offRoute > MaxOffRouteMeters)
            return null;

        // O veículo está entre route[segment] e route[segment + 1]; no fim do segmento já conta como na parada seguinte.
        var nextIndex = fraction >= 0.999 ? segment + 2 : segment + 1;
        if (targetIndex < nextIndex)
            return null;

        var projected = Interpolate(route[segment], route[segment + 1], fraction);
        var distance = projected.DistanceTo(route[segment + 1]);
        for (var i = segment + 1; i < targetIndex; i++)
            distance += route[i].DistanceTo(route[i + 1]);

        return Build(distance, targetIndex - (segment + 1), averageSpeedKmh);
    }

    private static EtaEstimate Build(double distanceMeters, int stopsAway, double? averageSpeedKmh)
    {
        var speed = averageSpeedKmh is > 0 ? Math.Max(averageSpeedKmh.Value, MinSpeedKmh) : DefaultSpeedKmh;
        var seconds = distanceMeters / (speed / 3.6);
        return new EtaEstimate(Math.Round(distanceMeters, 1), TimeSpan.FromSeconds(Math.Round(seconds)), stopsAway);
    }

    /// <summary>Acha o segmento mais próximo do veículo e a fração (0..1) percorrida nele.</summary>
    private static (int Segment, double Fraction, double DistanceMeters) ProjectOnRoute(
        IReadOnlyList<GeoCoordinate> route, GeoCoordinate point)
    {
        var best = (Segment: 0, Fraction: 0d, DistanceMeters: double.MaxValue);
        for (var i = 0; i < route.Count - 1; i++)
        {
            var t = ProjectionFraction(route[i], route[i + 1], point);
            var distance = Interpolate(route[i], route[i + 1], t).DistanceTo(point);
            // "<" mantém o primeiro segmento em empates, o que favorece o início da viagem em rotas circulares.
            if (distance < best.DistanceMeters - 0.01)
                best = (i, t, distance);
        }
        return best;
    }

    // Projeção equiretangular local: precisa o bastante para distâncias entre paradas (centenas de metros).
    private static double ProjectionFraction(GeoCoordinate a, GeoCoordinate b, GeoCoordinate p)
    {
        var cosLat = Math.Cos(GeoCoordinate.ToRadians(a.Latitude));
        var (bx, by) = ((b.Longitude - a.Longitude) * cosLat, b.Latitude - a.Latitude);
        var (px, py) = ((p.Longitude - a.Longitude) * cosLat, p.Latitude - a.Latitude);
        var lengthSquared = bx * bx + by * by;
        return lengthSquared == 0 ? 0 : Math.Clamp((px * bx + py * by) / lengthSquared, 0, 1);
    }

    private static GeoCoordinate Interpolate(GeoCoordinate a, GeoCoordinate b, double t) =>
        new(a.Latitude + (b.Latitude - a.Latitude) * t, a.Longitude + (b.Longitude - a.Longitude) * t);
}
