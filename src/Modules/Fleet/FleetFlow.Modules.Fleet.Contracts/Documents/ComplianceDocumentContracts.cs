using System.Text.Json.Serialization;

using FleetFlow.SharedKernel.Messaging;

namespace FleetFlow.Modules.Fleet.Contracts.Documents;

/// <summary>
/// Tipo de documento con caducidad (spec 022). Los tres primeros son de vehículo; el resto, de conductor.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ComplianceDocumentType>))]
public enum ComplianceDocumentType
{
    Itv,
    Insurance,
    Tachograph,
    DrivingLicence,
    Cap,
    TachographCard,
    MedicalCheck,
}

/// <summary>Semáforo de un documento: caducado (rojo), caduca en 30 días o menos (ámbar) o al día (verde).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ComplianceStatus>))]
public enum ComplianceStatus
{
    Expired,
    Expiring,
    Ok,
}

/// <summary>
/// Cuerpo del alta (POST) y de la edición (PUT) de un documento. Exactamente uno de <see cref="VehicleId"/> o
/// <see cref="DriverUserId"/>, según el tipo. No lleva TenantId: sale del JWT.
/// </summary>
public sealed record SaveComplianceDocumentRequest(
    ComplianceDocumentType? Type,
    Guid? VehicleId,
    Guid? DriverUserId,
    string? Reference,
    DateOnly? ExpiresOn);

/// <summary>Documento tal como lo devuelve la API. <see cref="Status"/> y <see cref="DaysLeft"/> se calculan con la fecha de hoy en Madrid.</summary>
public sealed record ComplianceDocumentDto(
    Guid Id,
    ComplianceDocumentType Type,
    Guid? VehicleId,
    string? VehiclePlate,
    Guid? DriverUserId,
    string? Reference,
    DateOnly ExpiresOn,
    ComplianceStatus Status,
    int DaysLeft);

/// <summary>Documento que caduca dentro de 30, 7 o 0 días, tal como viaja en el aviso diario.</summary>
public sealed record ExpiringComplianceDocument(
    Guid DocumentId,
    ComplianceDocumentType Type,
    string? VehiclePlate,
    Guid? DriverUserId,
    string? Reference,
    DateOnly ExpiresOn,
    int DaysLeft);

/// <summary>
/// Se publica (por el Outbox de Fleet) una vez al día y por empresa cuando algún documento caduca dentro de 30, 7 o 0 días.
/// Notifications lo convierte en un único correo para cada Admin de la empresa.
/// </summary>
public sealed record ComplianceDocumentsExpiringIntegrationEvent(
    Guid EventId,
    DateTimeOffset OccurredAt,
    Guid TenantId,
    DateOnly Date,
    IReadOnlyList<ExpiringComplianceDocument> Documents) : IIntegrationEvent;
