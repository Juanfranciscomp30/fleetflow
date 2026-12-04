using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Domain;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>Mapeo manual entidad → DTO (sin AutoMapper). El estado se calcula con la fecha de hoy en Madrid.</summary>
internal static class ComplianceDocumentMappings
{
    public static ComplianceDocumentDto ToDto(this ComplianceDocument document, string? vehiclePlate, DateOnly today) =>
        new(
            document.Id,
            document.Type,
            document.VehicleId,
            vehiclePlate,
            document.DriverUserId,
            document.Reference,
            document.ExpiresOn,
            ComplianceRules.StatusOf(document.ExpiresOn, today),
            ComplianceRules.DaysLeft(document.ExpiresOn, today));
}
