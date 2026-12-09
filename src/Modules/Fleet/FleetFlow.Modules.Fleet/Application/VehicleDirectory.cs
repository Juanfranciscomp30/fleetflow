using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Fleet.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>Implementación de <see cref="IVehicleDirectory"/>: el filtro global ya limita a la empresa actual y a los vehículos activos.</summary>
internal sealed class VehicleDirectory(FleetDbContext db, TimeProvider timeProvider) : IVehicleDirectory
{
    public Task<bool> IsActiveVehicleAsync(Guid vehicleId, CancellationToken ct) =>
        db.Vehicles.AnyAsync(v => v.Id == vehicleId, ct);

    public async Task<IReadOnlyList<VehicleDto>> ListActiveAsync(CancellationToken ct) =>
        await db.Vehicles.AsNoTracking().OrderBy(v => v.Plate).Select(v => v.ToDto()).ToListAsync(ct);

    public async Task<IReadOnlyDictionary<Guid, int>> GetWheelchairSpacesAsync(IReadOnlyCollection<Guid> vehicleIds, CancellationToken ct)
    {
        if (vehicleIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        return await db.Vehicles.AsNoTracking()
            .Where(v => vehicleIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.Id, v => v.WheelchairSpaces, ct);
    }

    public async Task<VehicleComplianceBlock?> GetExpiredDocumentsAsync(Guid vehicleId, CancellationToken ct)
    {
        var plate = await db.Vehicles.AsNoTracking().Where(v => v.Id == vehicleId).Select(v => v.Plate).FirstOrDefaultAsync(ct);
        if (plate is null)
        {
            return null;
        }

        // Caducado = la fecha ya pasó: un documento que caduca hoy todavía vale (spec 022).
        var today = FleetClock.Today(timeProvider);
        var expired = await db.ComplianceDocuments.AsNoTracking()
            .Where(d => d.VehicleId == vehicleId && d.ExpiresOn < today)
            .OrderBy(d => d.ExpiresOn)
            .ToListAsync(ct);
        return new VehicleComplianceBlock(
            plate,
            expired.Select(d => new ExpiredVehicleDocument(d.Type, LabelOf(d.Type), d.ExpiresOn)).ToList());
    }

    private static string LabelOf(ComplianceDocumentType type) => type switch
    {
        ComplianceDocumentType.Itv => "ITV",
        ComplianceDocumentType.Insurance => "seguro",
        ComplianceDocumentType.Tachograph => "tacógrafo",
        _ => type.ToString(),
    };
}
