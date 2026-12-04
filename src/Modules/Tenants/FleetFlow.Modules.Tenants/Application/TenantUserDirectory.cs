using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.Modules.Tenants.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Tenants.Application;

/// <summary>Implementación de <see cref="ITenantUserDirectory"/> sobre <see cref="TenantsDbContext"/>.</summary>
internal sealed class TenantUserDirectory(TenantsDbContext db) : ITenantUserDirectory
{
    // El filtro global limita a la empresa del JWT: un usuario de otra empresa no existe.
    public Task<TenantUserInfo?> FindInCurrentTenantAsync(Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new TenantUserInfo(u.Id, u.Email!, u.FullName, u.Role))
            .SingleOrDefaultAsync(ct);

    // Sin petición HTTP no hay empresa en el contexto: se filtra a mano por la empresa recibida.
    public async Task<IReadOnlyList<TenantUserInfo>> ListByRoleAsync(Guid tenantId, string role, CancellationToken ct) =>
        await db.Users.AsNoTracking()
            .IgnoreQueryFilters()
            .Where(u => u.TenantId == tenantId && u.Role == role)
            .OrderBy(u => u.Email)
            .Select(u => new TenantUserInfo(u.Id, u.Email!, u.FullName, u.Role))
            .ToListAsync(ct);
}
