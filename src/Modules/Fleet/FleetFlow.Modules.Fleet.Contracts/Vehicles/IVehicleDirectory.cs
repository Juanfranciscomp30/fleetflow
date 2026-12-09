using FleetFlow.Modules.Fleet.Contracts.Documents;

namespace FleetFlow.Modules.Fleet.Contracts.Vehicles;

/// <summary>Consulta síncrona que Fleet ofrece a otros módulos (por ejemplo, Incidents) sobre los vehículos de la empresa actual.</summary>
public interface IVehicleDirectory
{
    /// <summary>True si el vehículo existe, está activo y es de la empresa del usuario actual.</summary>
    Task<bool> IsActiveVehicleAsync(Guid vehicleId, CancellationToken ct);

    /// <summary>Vehículos activos de la empresa del usuario actual, por matrícula. Para desplegables de otros módulos.</summary>
    Task<IReadOnlyList<VehicleDto>> ListActiveAsync(CancellationToken ct);

    /// <summary>
    /// Plazas para silla de ruedas de los vehículos activos de la empresa actual (spec 026), por Id.
    /// Los que no existen, están dados de baja o son de otra empresa no aparecen.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, int>> GetWheelchairSpacesAsync(IReadOnlyCollection<Guid> vehicleIds, CancellationToken ct);

    /// <summary>
    /// Spec 028: documentos caducados (estado <c>Expired</c>, hoy en Madrid) del vehículo activo de la empresa actual.
    /// Null si el vehículo no existe, está de baja o es de otra empresa. Lista vacía si está al día.
    /// </summary>
    Task<VehicleComplianceBlock?> GetExpiredDocumentsAsync(Guid vehicleId, CancellationToken ct);
}

/// <summary>Matrícula del vehículo y sus documentos caducados (spec 028): mientras tenga alguno no puede trabajar.</summary>
public sealed record VehicleComplianceBlock(string Plate, IReadOnlyList<ExpiredVehicleDocument> Documents);

/// <summary>Documento caducado de un vehículo, con su nombre para mostrar ("ITV", "seguro", "tacógrafo").</summary>
public sealed record ExpiredVehicleDocument(ComplianceDocumentType Type, string Label, DateOnly ExpiresOn);
