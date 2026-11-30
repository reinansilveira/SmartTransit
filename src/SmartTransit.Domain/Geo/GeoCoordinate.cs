using SmartTransit.Domain.Common;

namespace SmartTransit.Domain.Geo;

/// <summary>Ponto WGS84 (o mesmo sistema do GPS e do GTFS).</summary>
public readonly record struct GeoCoordinate
{
    private const double EarthRadiusMeters = 6_371_008.8;

    public double Latitude { get; }
    public double Longitude { get; }

    public GeoCoordinate(double latitude, double longitude)
    {
        if (double.IsNaN(latitude) || latitude is < -90 or > 90)
            throw new DomainException("Latitude deve estar entre -90 e 90.");
        if (double.IsNaN(longitude) || longitude is < -180 or > 180)
            throw new DomainException("Longitude deve estar entre -180 e 180.");

        Latitude = latitude;
        Longitude = longitude;
    }

    /// <summary>Distância em metros pela fórmula de Haversine.</summary>
    public double DistanceTo(GeoCoordinate other)
    {
        var dLat = ToRadians(other.Latitude - Latitude);
        var dLon = ToRadians(other.Longitude - Longitude);
        var a = Math.Pow(Math.Sin(dLat / 2), 2) +
                Math.Cos(ToRadians(Latitude)) * Math.Cos(ToRadians(other.Latitude)) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * EarthRadiusMeters * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    internal static double ToRadians(double degrees) => degrees * Math.PI / 180;
}
