using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Domain;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Messaging;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Routes.Application.FamilyNotices;

/// <summary>Guarda el aviso de retraso para el banner del enlace de seguimiento (spec 025, CA-5). Idempotente por EventId.</summary>
internal sealed class FamilyNoticeRequestedHandler(DbContextOptions<RoutesDbContext> dbOptions)
    : IIntegrationEventHandler<FamilyNoticeRequestedIntegrationEvent>
{
    public async Task HandleAsync(FamilyNoticeRequestedIntegrationEvent integrationEvent, CancellationToken ct)
    {
        await using var db = TenantRoutesDbContext.Create(dbOptions, integrationEvent.TenantId);
        if (await db.FamilyNotices.AnyAsync(n => n.Id == integrationEvent.EventId, ct))
        {
            return;
        }

        db.FamilyNotices.Add(RouteFamilyNotice.Create(
            integrationEvent.EventId,
            integrationEvent.TenantId,
            integrationEvent.RouteId,
            integrationEvent.IncidentId,
            integrationEvent.Message,
            integrationEvent.DelayMinutes,
            integrationEvent.OccurredAt));
        await db.SaveChangesAsync(ct);
    }
}

/// <summary>El banner solo se ve mientras la incidencia siga Open o InProgress (spec 025, CA-5); al reabrirla vuelve.</summary>
internal sealed class IncidentStatusChangedHandler(DbContextOptions<RoutesDbContext> dbOptions)
    : IIntegrationEventHandler<IncidentStatusChangedIntegrationEvent>
{
    public async Task HandleAsync(IncidentStatusChangedIntegrationEvent integrationEvent, CancellationToken ct)
    {
        var active = integrationEvent.To is IncidentStatus.Open or IncidentStatus.InProgress;
        await using var db = TenantRoutesDbContext.Create(dbOptions, integrationEvent.TenantId);
        await db.FamilyNotices
            .Where(n => n.IncidentId == integrationEvent.IncidentId)
            .ExecuteUpdateAsync(set => set.SetProperty(n => n.Active, active), ct);
    }
}