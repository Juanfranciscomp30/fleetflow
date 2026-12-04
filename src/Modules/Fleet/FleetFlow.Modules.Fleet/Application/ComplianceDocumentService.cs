using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Domain;
using FleetFlow.Modules.Fleet.Infrastructure.Persistence;
using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>
/// Casos de uso de los documentos con caducidad (spec 022), con handlers propios y sin MediatR.
/// El filtro global del <see cref="FleetDbContext"/> limita todo a la empresa actual y oculta las bajas.
/// Los documentos de un vehículo dado de baja dejan de verse con él.
/// </summary>
internal sealed class ComplianceDocumentService(
    FleetDbContext db,
    ITenantContext tenantContext,
    ITenantUserDirectory users,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<ComplianceDocumentDto>> ListAsync(ComplianceStatus? status, Guid? vehicleId, CancellationToken ct)
    {
        var today = FleetClock.Today(timeProvider);
        var limit = today.AddDays(ComplianceRules.ExpiringWithinDays);

        var documents = db.ComplianceDocuments.AsQueryable();
        documents = status switch
        {
            ComplianceStatus.Expired => documents.Where(d => d.ExpiresOn < today),
            ComplianceStatus.Expiring => documents.Where(d => d.ExpiresOn >= today && d.ExpiresOn <= limit),
            ComplianceStatus.Ok => documents.Where(d => d.ExpiresOn > limit),
            _ => documents,
        };

        if (vehicleId is { } id)
        {
            documents = documents.Where(d => d.VehicleId == id);
        }

        return await ProjectAsync(documents, today, ct);
    }

    public async Task<IReadOnlyList<ComplianceDocumentDto>> ListForDriverAsync(Guid driverUserId, CancellationToken ct) =>
        await ProjectAsync(db.ComplianceDocuments.Where(d => d.DriverUserId == driverUserId), FleetClock.Today(timeProvider), ct);

    public async Task<ComplianceDocumentResult> GetAsync(Guid id, CancellationToken ct)
    {
        var today = FleetClock.Today(timeProvider);
        var found = await ProjectAsync(db.ComplianceDocuments.Where(d => d.Id == id), today, ct);
        return found.Count == 1 ? ComplianceDocumentResult.Ok(found[0]) : ComplianceDocumentResult.NotFound;
    }

    public async Task<ComplianceDocumentResult> CreateAsync(SaveComplianceDocumentRequest request, CancellationToken ct)
    {
        if (await ValidateAsync(request, ct) is { Count: > 0 } errors)
        {
            return ComplianceDocumentResult.Invalid(errors);
        }

        var tenantId = tenantContext.TenantId
            ?? throw new InvalidOperationException("No hay empresa en el contexto: el endpoint debe exigir el claim tenant_id.");

        var document = ComplianceDocument.Create(tenantId, request.Type!.Value, request.VehicleId, request.DriverUserId, request.Reference, request.ExpiresOn!.Value);
        if (await DuplicateAsync(document, ct))
        {
            return ComplianceDocumentResult.Duplicate;
        }

        db.ComplianceDocuments.Add(document);
        return await SaveAsync(document, ct);
    }

    public async Task<ComplianceDocumentResult> UpdateAsync(Guid id, SaveComplianceDocumentRequest request, CancellationToken ct)
    {
        var document = await db.ComplianceDocuments.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (document is null || !await HolderIsActiveAsync(document, ct))
        {
            return ComplianceDocumentResult.NotFound;
        }

        if (await ValidateAsync(request, ct, unchangedDriver: document.DriverUserId) is { Count: > 0 } errors)
        {
            return ComplianceDocumentResult.Invalid(errors);
        }

        document.Update(request.Type!.Value, request.VehicleId, request.DriverUserId, request.Reference, request.ExpiresOn!.Value);
        if (await DuplicateAsync(document, ct))
        {
            return ComplianceDocumentResult.Duplicate;
        }

        return await SaveAsync(document, ct);
    }

    public async Task<ComplianceDocumentResult> DeleteAsync(Guid id, CancellationToken ct)
    {
        var document = await db.ComplianceDocuments.FirstOrDefaultAsync(d => d.Id == id, ct);
        if (document is null || !await HolderIsActiveAsync(document, ct))
        {
            return ComplianceDocumentResult.NotFound;
        }

        document.Delete(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(ct);
        return ComplianceDocumentResult.Ok(document.ToDto(null, FleetClock.Today(timeProvider)));
    }

    /// <summary>
    /// Forma de la petición y, si es correcta, que el vehículo o el conductor sean de la empresa. Al renovar un documento
    /// sin cambiar de conductor (<paramref name="unchangedDriver"/>) no se vuelve a exigir que siga siendo conductor:
    /// si cambió de rol, su documento se puede seguir renovando o dar de baja.
    /// </summary>
    private async Task<Dictionary<string, string[]>> ValidateAsync(SaveComplianceDocumentRequest request, CancellationToken ct, Guid? unchangedDriver = null)
    {
        var errors = ComplianceDocumentValidator.Validate(request);
        if (errors.Count > 0)
        {
            return errors;
        }

        if (request.VehicleId is { } vehicleId && !await db.Vehicles.AnyAsync(v => v.Id == vehicleId, ct))
        {
            errors[nameof(request.VehicleId)] = ["El vehículo no existe en tu empresa."];
        }

        if (request.DriverUserId is { } driverId
            && driverId != unchangedDriver
            && await users.FindInCurrentTenantAsync(driverId, ct) is not { Role: Roles.Driver })
        {
            errors[nameof(request.DriverUserId)] = ["El conductor no existe en tu empresa."];
        }

        return errors;
    }

    private Task<bool> HolderIsActiveAsync(ComplianceDocument document, CancellationToken ct) =>
        document.VehicleId is { } vehicleId ? db.Vehicles.AnyAsync(v => v.Id == vehicleId, ct) : Task.FromResult(true);

    private Task<bool> DuplicateAsync(ComplianceDocument document, CancellationToken ct) =>
        db.ComplianceDocuments.AnyAsync(
            d => d.Id != document.Id
                && d.Type == document.Type
                && d.VehicleId == document.VehicleId
                && d.DriverUserId == document.DriverUserId,
            ct);

    /// <summary>
    /// Guarda y traduce la violación del índice único (dos altas simultáneas del mismo tipo y titular) a 409.
    /// </summary>
    private async Task<ComplianceDocumentResult> SaveAsync(ComplianceDocument document, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return ComplianceDocumentResult.Duplicate;
        }

        var plate = document.VehicleId is { } vehicleId
            ? await db.Vehicles.Where(v => v.Id == vehicleId).Select(v => v.Plate).FirstOrDefaultAsync(ct)
            : null;
        return ComplianceDocumentResult.Ok(document.ToDto(plate, FleetClock.Today(timeProvider)));
    }

    /// <summary>Une cada documento con la matrícula de su vehículo (si sigue activo) y lo pasa a DTO.</summary>
    private async Task<IReadOnlyList<ComplianceDocumentDto>> ProjectAsync(IQueryable<ComplianceDocument> documents, DateOnly today, CancellationToken ct)
    {
        var rows = await (
                from d in documents.AsNoTracking()
                join v in db.Vehicles on d.VehicleId equals v.Id into vehicles
                from v in vehicles.DefaultIfEmpty()
                where d.VehicleId == null || v != null
                orderby d.ExpiresOn, d.Type
                select new { Document = d, Plate = v == null ? null : v.Plate })
            .ToListAsync(ct);

        return rows.Select(r => r.Document.ToDto(r.Plate, today)).ToList();
    }
}
