using SmartTransit.Domain.Common;
using SmartTransit.Domain.Geo;

namespace SmartTransit.Domain.Stops;

public class Stop
{
    public long Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Code { get; private set; }

    /// <summary>Identificador da parada no feed GTFS de origem, quando importada.</summary>
    public string? GtfsId { get; private set; }

    public double Latitude { get; private set; }
    public double Longitude { get; private set; }

    public GeoCoordinate Location => new(Latitude, Longitude);

    private Stop() { }

    public Stop(string name, GeoCoordinate location, string? code = null, string? gtfsId = null)
    {
        Update(name, location, code);
        GtfsId = Guard.Optional(gtfsId, "GtfsId", 64);
    }

    public void Update(string name, GeoCoordinate location, string? code)
    {
        Name = Guard.NotBlank(name, "Nome da parada", 200);
        Code = Guard.Optional(code, "Código da parada", 32);
        Latitude = location.Latitude;
        Longitude = location.Longitude;
    }
}
