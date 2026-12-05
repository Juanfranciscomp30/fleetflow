using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.Modules.Tenants.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Tenants.Application;

/// <summary>Implementación de <see cref="ITenantDirectory"/>. Las empresas no son datos de una empresa: no hay filtro global.</summary>
internal sealed class TenantDirectory(TenantsDbContext db) : ITenantDirectory
{
    public Task<string?> GetNameAsync(Guid tenantId, CancellationToken ct) =>
        db.Tenants.AsNoTracking().Where(t => t.Id == tenantId).Select(t => (string?)t.Name).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> ListIdsAsync(CancellationToken ct) =>
        await db.Tenants.AsNoTracking().OrderBy(t => t.Id).Select(t => t.Id).ToListAsync(ct);
}
