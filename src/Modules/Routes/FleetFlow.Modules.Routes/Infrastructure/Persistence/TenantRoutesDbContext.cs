using FleetFlow.Modules.Routes.Application;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Routes.Infrastructure.Persistence;

/// <summary>
/// DbContext fijado a una empresa concreta, ajeno al JWT de la petición: para la página pública (spec 021) y para
/// los manejadores del Outbox (spec 025), que no tienen usuario. El filtro global nunca se desactiva.
/// </summary>
internal static class TenantRoutesDbContext
{
    public static RoutesDbContext Create(DbContextOptions<RoutesDbContext> options, Guid tenantId)
    {
        var tenantContext = new TenantContext(new DetachedHttpContextAccessor());
        tenantContext.UseTenant(tenantId);
        return new RoutesDbContext(options, tenantContext);
    }
}