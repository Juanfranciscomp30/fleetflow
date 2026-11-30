using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Fleet.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>Implementación de <see cref="IVehicleDirectory"/>: el filtro global ya limita a la empresa actual y a los vehículos activos.</summary>
internal sealed class VehicleDirectory(FleetDbContext db) : IVehicleDirectory
{
    public Task<bool> IsActiveVehicleAsync(Guid vehicleId, CancellationToken ct) =>
        db.Vehicles.AnyAsync(v => v.Id == vehicleId, ct);

    public async Task<IReadOnlyList<VehicleDto>> ListActiveAsync(CancellationToken ct) =>
        await db.Vehicles.AsNoTracking().OrderBy(v => v.Plate).Select(v => v.ToDto()).ToListAsync(ct);
}
