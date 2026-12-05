using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Fleet.Domain;

/// <summary>
/// Documento con caducidad de un vehículo (ITV, seguro, tacógrafo) o de un conductor (carnet, CAP...), spec 022.
/// Tiene exactamente un titular según su tipo. El estado no se guarda: se calcula con la fecha de hoy en Madrid.
/// La baja es lógica (<see cref="DeletedAt"/>).
/// </summary>
public sealed class ComplianceDocument : ITenantOwned
{
    public const int ReferenceMaxLength = 50;

    private ComplianceDocument()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public ComplianceDocumentType Type { get; private set; }

    public Guid? VehicleId { get; private set; }

    public Guid? DriverUserId { get; private set; }

    public string? Reference { get; private set; }

    public DateOnly ExpiresOn { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public static ComplianceDocument Create(Guid tenantId, ComplianceDocumentType type, Guid? vehicleId, Guid? driverUserId, string? reference, DateOnly expiresOn)
    {
        var document = new ComplianceDocument { Id = Guid.CreateVersion7(), TenantId = tenantId };
        document.Update(type, vehicleId, driverUserId, reference, expiresOn);
        return document;
    }

    public void Update(ComplianceDocumentType type, Guid? vehicleId, Guid? driverUserId, string? reference, DateOnly expiresOn)
    {
        var forVehicle = ComplianceRules.IsVehicleType(type);
        Type = type;
        VehicleId = forVehicle ? vehicleId : null;
        DriverUserId = forVehicle ? null : driverUserId;
        Reference = string.IsNullOrWhiteSpace(reference) ? null : reference.Trim();
        ExpiresOn = expiresOn;
    }

    public void Delete(DateTimeOffset now) => DeletedAt ??= now;
}
