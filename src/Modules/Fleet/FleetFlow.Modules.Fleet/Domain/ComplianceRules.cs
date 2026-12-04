
using FleetFlow.Modules.Fleet.Contracts.Documents;

namespace FleetFlow.Modules.Fleet.Domain;

/// <summary>Reglas del semáforo de caducidades (spec 022).</summary>
public static class ComplianceRules
{
    /// <summary>Un documento que caduca en este número de días o menos está en ámbar.</summary>
    public const int ExpiringWithinDays = 30;

    public static bool IsVehicleType(ComplianceDocumentType type) =>
        type is ComplianceDocumentType.Itv or ComplianceDocumentType.Insurance or ComplianceDocumentType.Tachograph;

    /// <summary>Días que faltan para la caducidad (negativo si ya caducó). El documento es válido hasta el final de <paramref name="expiresOn"/>.</summary>
    public static int DaysLeft(DateOnly expiresOn, DateOnly today) => expiresOn.DayNumber - today.DayNumber;

    public static ComplianceStatus StatusOf(DateOnly expiresOn, DateOnly today) => DaysLeft(expiresOn, today) switch
    {
        < 0 => ComplianceStatus.Expired,
        <= ExpiringWithinDays => ComplianceStatus.Expiring,
        _ => ComplianceStatus.Ok,
    };
}
