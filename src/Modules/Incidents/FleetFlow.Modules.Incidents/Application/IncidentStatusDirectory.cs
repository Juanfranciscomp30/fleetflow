using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Incidents.Application;

/// <summary>
/// Estado actual de las incidencias para el banner del enlace de seguimiento (spec 025). Se consulta en el momento,
/// así el banner nunca depende del orden en que lleguen los eventos. DbContext fijado a la empresa indicada.
/// </summary>
internal sealed class IncidentStatusDirectory(DbContextOptions<IncidentsDbContext> dbOptions) : IIncidentStatusDirectory
{
    public async Task<IReadOnlySet<Guid>> ActiveAmongAsync(Guid tenantId, IReadOnlyCollection<Guid> incidentIds, CancellationToken ct)
    {
        if (incidentIds.Count == 0)
        {
            return new HashSet<Guid>();
        }

        // Sin el HttpContext de la petición: el JWT que pudiera traer no debe mezclarse con la empresa indicada.
        var tenantContext = new TenantContext(new NoHttpContextAccessor());
        tenantContext.UseTenant(tenantId);
        await using var db = new IncidentsDbContext(dbOptions, tenantContext);
        var active = await db.Incidents.AsNoTracking()
            .Where(i => incidentIds.Contains(i.Id) && (i.Status == IncidentStatus.Open || i.Status == IncidentStatus.InProgress))
            .Select(i => i.Id)
            .ToListAsync(ct);
        return active.ToHashSet();
    }

    private sealed class NoHttpContextAccessor : IHttpContextAccessor
    {
        public HttpContext? HttpContext
        {
            get => null;
            set { }
        }
    }
}