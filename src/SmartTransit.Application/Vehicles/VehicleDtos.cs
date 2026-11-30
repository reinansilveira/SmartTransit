using System.ComponentModel.DataAnnotations;
using SmartTransit.Domain.Vehicles;

namespace SmartTransit.Application.Vehicles;

public sealed record VehicleRequest(
    [property: Required, StringLength(32)] string Prefix,
    [property: Required, StringLength(100)] string Model,
    long? LineId = null);

public sealed record VehicleResponse(long Id, string Prefix, string Model, long? LineId)
{
    public static VehicleResponse From(Vehicle vehicle) => new(vehicle.Id, vehicle.Prefix, vehicle.Model, vehicle.LineId);
}
