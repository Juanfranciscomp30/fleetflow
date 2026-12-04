using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Fleet.Domain;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>Mapeo manual entidad → DTO (sin AutoMapper).</summary>
internal static class VehicleMappings
{
    public static VehicleDto ToDto(this Vehicle vehicle) =>
        new(vehicle.Id, vehicle.Plate, vehicle.Brand, vehicle.Model, vehicle.Seats, vehicle.WheelchairSpaces);
}
