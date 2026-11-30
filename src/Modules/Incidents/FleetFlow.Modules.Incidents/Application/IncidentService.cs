using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Domain;
using FleetFlow.Modules.Incidents.Infrastructure;
using FleetFlow.Modules.Incidents.Infrastructure.Outbox;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Incidents.Application;

/// <summary>
/// Casos de uso de incidencias (handlers propios, sin MediatR). El filtro global del <see cref="IncidentsDbContext"/>
/// limita todo a la empresa actual; aquí solo se añade "el conductor ve lo suyo".
/// Cada cambio guarda su evento de integración en el Outbox en la misma transacción (un único SaveChanges).
/// </summary>
internal sealed class IncidentService(
    IncidentsDbContext db,
    ITenantContext tenantContext,
    CurrentUser currentUser,
    IVehicleDirectory vehicles,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<IncidentSummaryDto>> ListAsync(IncidentStatus? status, CancellationToken ct)
    {
        var query = Visible().AsNoTracking();
        if (status is not null)
        {
            query = query.Where(i => i.Status == status);
        }

        return await query
            .OrderByDescending(i => i.ReportedAt)
            .ThenByDescending(i => i.Id)
            .Select(i => new IncidentSummaryDto(i.Id, i.Type, i.Title, i.Status, i.VehicleId, i.RouteId, i.ReportedBy, i.ReportedAt))
            .ToListAsync(ct);
    }

    public async Task<IncidentResult> GetAsync(Guid id, CancellationToken ct)
    {
        var incident = await Visible().AsNoTracking().Include(i => i.History).FirstOrDefaultAsync(i => i.Id == id, ct);
        return incident is null ? IncidentResult.NotFound : IncidentResult.Ok(incident.ToDto(CanManage));
    }

    public async Task<IncidentResult> ReportAsync(ReportIncidentRequest request, CancellationToken ct)
    {
        var errors = IncidentValidator.Validate(request);
        if (!errors.ContainsKey(nameof(request.VehicleId)) && request.VehicleId is { } vehicleId && !await vehicles.IsActiveVehicleAsync(vehicleId, ct))
        {
            errors[nameof(request.VehicleId)] = ["El vehículo no existe o no es de tu empresa."];
        }

        if (errors.Count > 0)
        {
            return IncidentResult.Invalid(errors);
        }

        var tenantId = tenantContext.TenantId
            ?? throw new InvalidOperationException("No hay empresa en el contexto: el endpoint debe exigir el claim tenant_id.");
        var now = timeProvider.GetUtcNow();

        var incident = Incident.Report(
            tenantId, request.Type!.Value, request.Title!, request.Description, request.VehicleId, request.RouteId, currentUser.Id, now);
        db.Incidents.Add(incident);
        db.OutboxMessages.Add(OutboxMessage.From(new IncidentReportedIntegrationEvent(
            Guid.CreateVersion7(now), now, tenantId, incident.Id, incident.Type, incident.Title, incident.VehicleId, incident.RouteId)));

        await db.SaveChangesAsync(ct);
        return IncidentResult.Ok(incident.ToDto(CanManage));
    }

    public async Task<IncidentResult> ChangeStatusAsync(Guid id, ChangeIncidentStatusRequest request, CancellationToken ct)
    {
        var incident = await db.Incidents.Include(i => i.History).FirstOrDefaultAsync(i => i.Id == id, ct);
        if (incident is null)
        {
            return IncidentResult.NotFound;
        }

        var errors = IncidentValidator.Validate(request);
        if (errors.Count > 0)
        {
            return IncidentResult.Invalid(errors);
        }

        var from = incident.Status;
        var to = request.Status!.Value;
        var now = timeProvider.GetUtcNow();

        switch (incident.ChangeStatus(to, request.Comment, currentUser.Id, now))
        {
            case TransitionOutcome.InvalidTransition:
                return IncidentResult.InvalidTransition(incident.ToDto(CanManage));
            case TransitionOutcome.CommentRequired:
                return IncidentResult.Invalid(new() { [nameof(request.Comment)] = ["Para marcarla como resuelta, indica qué se hizo."] });
        }

        db.OutboxMessages.Add(OutboxMessage.From(new IncidentStatusChangedIntegrationEvent(
            Guid.CreateVersion7(now), now, incident.TenantId, incident.Id, from, to)));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Otro usuario la cambió a la vez: su cambio gana y este se rechaza como transición ya no válida (409).
            db.ChangeTracker.Clear();
            var current = await db.Incidents.AsNoTracking().Include(i => i.History).FirstAsync(i => i.Id == id, ct);
            return IncidentResult.InvalidTransition(current.ToDto(CanManage));
        }

        return IncidentResult.Ok(incident.ToDto(CanManage));
    }

    /// <summary>Vehículos activos de la empresa para el desplegable del reporte (también para el conductor, que no gestiona la flota).</summary>
    public Task<IReadOnlyList<VehicleDto>> ListVehiclesAsync(CancellationToken ct) => vehicles.ListActiveAsync(ct);

    /// <summary>El conductor no cambia estados: a él se le devuelven las transiciones vacías.</summary>
    private bool CanManage => !currentUser.OnlySeesOwn;

    /// <summary>Incidencias que el usuario puede ver: todas las de su empresa, o solo las suyas si es conductor.</summary>
    private IQueryable<Incident> Visible()
    {
        if (!currentUser.OnlySeesOwn)
        {
            return db.Incidents;
        }

        var userId = currentUser.Id;
        return db.Incidents.Where(i => i.ReportedBy == userId);
    }
}
