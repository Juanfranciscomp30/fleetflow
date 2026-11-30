using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Http;

namespace FleetFlow.Modules.Fleet.Infrastructure;

/// <summary>
/// Lee la empresa del claim <c>tenant_id</c> del usuario autenticado.
/// Provisional hasta que se fusione el módulo Tenants: se registra con TryAdd, así que si Tenants
/// registra antes su propia implementación de <see cref="ITenantContext"/>, se usa la suya.
/// </summary>
internal sealed class HttpTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public const string ClaimType = "tenant_id";

    public Guid? TenantId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst(ClaimType)?.Value, out var tenantId) ? tenantId : null;
}
