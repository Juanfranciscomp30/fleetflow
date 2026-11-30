namespace FleetFlow.Modules.Fleet.Contracts.Vehicles;

/// <summary>Consulta síncrona que Fleet ofrece a otros módulos (por ejemplo, Incidents) sobre los vehículos de la empresa actual.</summary>
public interface IVehicleDirectory
{
    /// <summary>True si el vehículo existe, está activo y es de la empresa del usuario actual.</summary>
    Task<bool> IsActiveVehicleAsync(Guid vehicleId, CancellationToken ct);
}
