using System.ComponentModel.DataAnnotations;
using SmartTransit.Domain.Stops;

namespace SmartTransit.Application.Stops;

public sealed record StopRequest(
    [property: Required, StringLength(200)] string Name,
    [property: Range(-90, 90)] double Latitude,
    [property: Range(-180, 180)] double Longitude,
    [property: StringLength(32)] string? Code = null);

public sealed record StopResponse(long Id, string Name, string? Code, double Latitude, double Longitude)
{
    public static StopResponse From(Stop stop) => new(stop.Id, stop.Name, stop.Code, stop.Latitude, stop.Longitude);
}

public sealed record NearbyStopResponse(long Id, string Name, string? Code, double Latitude, double Longitude, double DistanceMeters);
