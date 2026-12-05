using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.Modules.Tenants.Infrastructure;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Tenants.Application;

/// <summary>Implementación de <see cref="ITenantUserDirectory"/> sobre <see cref="TenantsDbContext"/>, siempre con el filtro global.</summary>
internal sealed class TenantUserDirectory(TenantsDbContext db, IServiceScopeFactory scopeFactory) : ITenantUserDirectory
{
    // El filtro global limita a la empresa del JWT: un usuario de otra empresa no existe.
    public Task<TenantUserInfo?> FindInCurrentTenantAsync(Guid userId, CancellationToken ct) =>
        db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new TenantUserInfo(u.Id, u.Email!, u.FullName, u.Role))
            .SingleOrDefaultAsync(ct);

    // Sin petición HTTP no hay empresa en el contexto: se abre un scope propio con la empresa recibida, así el
    // filtro global sigue aislando (y TenantContext.UseTenant impide pisar la empresa de un usuario autenticado).
    public async Task<IReadOnlyList<TenantUserInfo>> ListByRoleAsync(Guid tenantId, string role, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContext>().UseTenant(tenantId);
        return await scope.ServiceProvider.GetRequiredService<TenantsDbContext>().Users.AsNoTracking()
            .Where(u => u.Role == role)
            .OrderBy(u => u.Email)
            .Select(u => new TenantUserInfo(u.Id, u.Email!, u.FullName, u.Role))
            .ToListAsync(ct);
    }
}
