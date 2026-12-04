using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Domain;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>
/// Validación de forma de <see cref="SaveComplianceDocumentRequest"/>: un error por campo (Type, VehicleId, DriverUserId,
/// ExpiresOn, Reference). Que el vehículo o el conductor existan en la empresa se comprueba después, en el servicio.
/// </summary>
internal static class ComplianceDocumentValidator
{
    public static Dictionary<string, string[]> Validate(SaveComplianceDocumentRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Type is not { } type || !Enum.IsDefined(type))
        {
            errors[nameof(request.Type)] = ["El tipo de documento es obligatorio y debe ser uno de los admitidos."];
        }
        else if (ComplianceRules.IsVehicleType(type))
        {
            if (request.VehicleId is null || request.VehicleId == Guid.Empty)
            {
                errors[nameof(request.VehicleId)] = ["Un documento de vehículo necesita el vehículo."];
            }

            if (request.DriverUserId is not null)
            {
                errors[nameof(request.DriverUserId)] = ["Un documento de vehículo no lleva conductor."];
            }
        }
        else
        {
            if (request.DriverUserId is null || request.DriverUserId == Guid.Empty)
            {
                errors[nameof(request.DriverUserId)] = ["Un documento de conductor necesita el conductor."];
            }

            if (request.VehicleId is not null)
            {
                errors[nameof(request.VehicleId)] = ["Un documento de conductor no lleva vehículo."];
            }
        }

        if (request.ExpiresOn is null)
        {
            errors[nameof(request.ExpiresOn)] = ["La fecha de caducidad es obligatoria."];
        }

        if (request.Reference is { } reference && reference.Trim().Length > ComplianceDocument.ReferenceMaxLength)
        {
            errors[nameof(request.Reference)] = [$"La referencia admite como máximo {ComplianceDocument.ReferenceMaxLength} caracteres."];
        }

        return errors;
    }
}
