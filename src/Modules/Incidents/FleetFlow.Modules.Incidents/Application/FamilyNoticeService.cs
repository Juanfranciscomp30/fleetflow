using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Domain;
using FleetFlow.Modules.Incidents.Infrastructure;
using FleetFlow.Modules.Incidents.Infrastructure.Outbox;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Incidents.Application;

internal enum FamilyNoticeFailure
{
    None,
    NotFound,
    Invalid,
    NotAllowed,
    TooSoon,
}

/// <summary>Resultado del aviso. <paramref name="Detail"/> explica el 409 o el 429.</summary>
internal sealed record FamilyNoticeResult(
    FamilyNoticeFailure Failure, FamilyNoticeSentDto? Sent = null, Dictionary<string, string[]>? Errors = null, string? Detail = null);

/// <summary>
/// Aviso de retraso a las familias de la ruta de una incidencia (spec 025). Guarda el aviso y su evento en el Outbox
/// en la misma transacción: Routes lo muestra en el enlace de seguimiento y Notifications envía los correos.
/// </summary>
internal sealed class FamilyNoticeService(
    IncidentsDbContext db,
    ITenantContext tenantContext,
    CurrentUser currentUser,
    IFamilyContactDirectory families,
    TimeProvider timeProvider)
{
    private static readonly IncidentType[] NoticeTypes = [IncidentType.Delay, IncidentType.Breakdown];
    private static readonly IncidentStatus[] ActiveStatuses = [IncidentStatus.Open, IncidentStatus.InProgress];

    public async Task<FamilyNoticeResult> SendAsync(Guid incidentId, SendFamilyNoticeRequest request, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // Primero se bloquea la incidencia (solo de la empresa del JWT) y después se lee: así se ve el estado ya
        // confirmado de un cambio simultáneo y dos avisos a la vez no pueden saltarse el antirráfaga.
        var tenantId = tenantContext.TenantId
            ?? throw new InvalidOperationException("No hay empresa en el contexto: el endpoint debe exigir el claim tenant_id.");
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM incidents.incidents WHERE \"Id\" = {incidentId} AND \"TenantId\" = {tenantId} FOR UPDATE", ct);

        // El filtro global limita a la empresa del JWT: la incidencia de otra empresa no existe (404).
        var incident = await db.Incidents.AsNoTracking().FirstOrDefaultAsync(i => i.Id == incidentId, ct);
        if (incident is null)
        {
            return new(FamilyNoticeFailure.NotFound);
        }

        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return new(FamilyNoticeFailure.Invalid, Errors: errors);
        }

        if (!NoticeTypes.Contains(incident.Type) || incident.RouteId is not { } routeId)
        {
            return new(FamilyNoticeFailure.NotAllowed, Detail: "Solo se avisa a las familias de retrasos o averías con ruta.");
        }

        if (!ActiveStatuses.Contains(incident.Status))
        {
            return new(FamilyNoticeFailure.NotAllowed, Detail: "La incidencia ya está resuelta o cerrada.");
        }

        var now = timeProvider.GetUtcNow();
        var since = now - IncidentFamilyNotice.MinInterval;
        if (await db.FamilyNotices.AnyAsync(n => n.IncidentId == incident.Id && n.SentAt > since, ct))
        {
            return new(FamilyNoticeFailure.TooSoon, Detail: "Ya se avisó a las familias hace menos de 15 minutos.");
        }

        var contacts = await families.GetAsync(incident.TenantId, routeId, ct);
        var notice = IncidentFamilyNotice.Create(incident, request.Message!, request.DelayMinutes, currentUser.Id, now);
        db.FamilyNotices.Add(notice);
        db.OutboxMessages.Add(OutboxMessage.From(new FamilyNoticeRequestedIntegrationEvent(
            Guid.CreateVersion7(now), now, incident.TenantId, incident.Id, routeId, notice.Message, notice.DelayMinutes)));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return new(FamilyNoticeFailure.None, new FamilyNoticeSentDto(contacts?.Contacts.Count ?? 0));
    }

    private static Dictionary<string, string[]> Validate(SendFamilyNoticeRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        var length = request.Message?.Trim().Length ?? 0;
        if (length is < IncidentFamilyNotice.MinMessageLength or > IncidentFamilyNotice.MaxMessageLength)
        {
            errors[nameof(request.Message)] =
                [$"El mensaje es obligatorio, de {IncidentFamilyNotice.MinMessageLength} a {IncidentFamilyNotice.MaxMessageLength} caracteres."];
        }

        if (request.DelayMinutes is < IncidentFamilyNotice.MinDelayMinutes or > IncidentFamilyNotice.MaxDelayMinutes)
        {
            errors[nameof(request.DelayMinutes)] =
                [$"El retraso va de {IncidentFamilyNotice.MinDelayMinutes} a {IncidentFamilyNotice.MaxDelayMinutes} minutos."];
        }

        return errors;
    }
}