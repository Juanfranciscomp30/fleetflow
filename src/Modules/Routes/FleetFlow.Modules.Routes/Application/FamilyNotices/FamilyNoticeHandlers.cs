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