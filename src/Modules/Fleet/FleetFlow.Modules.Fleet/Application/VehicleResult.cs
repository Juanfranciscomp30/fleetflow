using FleetFlow.Modules.Fleet.Contracts.Vehicles;

namespace FleetFlow.Modules.Fleet.Application;

internal enum VehicleFailure
{
    None,
    Invalid,
    NotFound,
    DuplicatePlate,
}

/// <summary>Resultado de un caso de uso de vehículos. Los endpoints lo traducen a códigos HTTP.</summary>
internal sealed record VehicleResult(VehicleFailure Failure, VehicleDto? Vehicle = null, Dictionary<string, string[]>? Errors = null)
{
    public static VehicleResult Ok(VehicleDto vehicle) => new(VehicleFailure.None, vehicle);

    public static VehicleResult Invalid(Dictionary<string, string[]> errors) => new(VehicleFailure.Invalid, Errors: errors);

    public static readonly VehicleResult NotFound = new(VehicleFailure.NotFound);

    public static readonly VehicleResult DuplicatePlate = new(VehicleFailure.DuplicatePlate);
}
