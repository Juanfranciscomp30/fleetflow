using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Fleet.Domain;
using FleetFlow.Modules.Fleet.Infrastructure.Persistence;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>
/// Casos de uso del CRUD de vehículos (handlers propios, sin MediatR).
/// El filtro global del <see cref="FleetDbContext"/> ya limita todas las consultas a la empresa actual
/// y oculta los vehículos dados de baja, así que aquí no se filtra por TenantId a mano.
/// </summary>
internal sealed class VehicleService(FleetDbContext db, ITenantContext tenantContext, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<VehicleDto>> ListAsync(CancellationToken ct) =>
        await db.Vehicles
            .AsNoTracking()
            .OrderBy(v => v.Plate)
            .Select(v => v.ToDto())
            .ToListAsync(ct);

    public async Task<VehicleResult> GetAsync(Guid id, CancellationToken ct)
    {
        var vehicle = await db.Vehicles.AsNoTracking().FirstOrDefaultAsync(v => v.Id == id, ct);
        return vehicle is null ? VehicleResult.NotFound : VehicleResult.Ok(vehicle.ToDto());
    }

    public async Task<VehicleResult> CreateAsync(SaveVehicleRequest request, CancellationToken ct)
    {
        var errors = VehicleValidator.Validate(request);
        if (errors.Count > 0)
        {
            return VehicleResult.Invalid(errors);
        }

        var tenantId = tenantContext.TenantId
            ?? throw new InvalidOperationException("No hay empresa en el contexto: el endpoint debe exigir el claim tenant_id.");

        var vehicle = Vehicle.Create(tenantId, request.Plate!, request.Brand!, request.Model!, request.Seats, request.WheelchairSpaces);
        if (await PlateInUseAsync(vehicle.Plate, exceptId: null, ct))
        {
            return VehicleResult.DuplicatePlate;
        }

        db.Vehicles.Add(vehicle);
        return await SaveAsync(vehicle, ct);
    }

    public async Task<VehicleResult> UpdateAsync(Guid id, SaveVehicleRequest request, CancellationToken ct)
    {
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vehicle is null)
        {
            return VehicleResult.NotFound;
        }

        var errors = VehicleValidator.Validate(request);
        if (errors.Count > 0)
        {
            return VehicleResult.Invalid(errors);
        }

        vehicle.Update(request.Plate!, request.Brand!, request.Model!, request.Seats, request.WheelchairSpaces);
        if (await PlateInUseAsync(vehicle.Plate, exceptId: vehicle.Id, ct))
        {
            return VehicleResult.DuplicatePlate;
        }

        return await SaveAsync(vehicle, ct);
    }

    public async Task<VehicleResult> DeleteAsync(Guid id, CancellationToken ct)
    {
        var vehicle = await db.Vehicles.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (vehicle is null)
        {
            return VehicleResult.NotFound;
        }

        var now = timeProvider.GetUtcNow();
        vehicle.Delete(now);

        // Sus documentos con caducidad se van con él (spec 022): no avisan ni ocupan el hueco del índice único.
        foreach (var document in await db.ComplianceDocuments.Where(d => d.VehicleId == vehicle.Id).ToListAsync(ct))
        {
            document.Delete(now);
        }

        await db.SaveChangesAsync(ct);
        return VehicleResult.Ok(vehicle.ToDto());
    }

    private Task<bool> PlateInUseAsync(string plate, Guid? exceptId, CancellationToken ct) =>
        db.Vehicles.AnyAsync(v => v.Plate == plate && v.Id != exceptId, ct);

    /// <summary>
    /// Guarda y traduce la violación del índice único (dos altas simultáneas con la misma matrícula) a 409.
    /// La comprobación previa cubre el caso normal; el índice garantiza la regla.
    /// </summary>
    private async Task<VehicleResult> SaveAsync(Vehicle vehicle, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return VehicleResult.Ok(vehicle.ToDto());
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return VehicleResult.DuplicatePlate;
        }
    }
}
