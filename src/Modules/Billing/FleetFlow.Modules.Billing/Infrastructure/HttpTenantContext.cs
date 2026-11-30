using System.Security.Claims;

using FleetFlow.SharedKernel.MultiTenancy;

using Microsoft.AspNetCore.Http;

namespace FleetFlow.Modules.Billing.Infrastructure;

/// <summary>
/// Lee la empresa del claim <c>tenant_id</c>. Provisional hasta que se fusione Tenants: se registra con TryAdd,
/// así que si otro módulo registra antes su <see cref="ITenantContext"/>, se usa el suyo.
/// </summary>
internal sealed class HttpTenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public const string ClaimType = "tenant_id";

    public Guid? TenantId =>
        httpContextAccessor.HttpContext is { } context && TryGetTenantId(context.User, out var tenantId) ? tenantId : null;

    public static bool TryGetTenantId(ClaimsPrincipal user, out Guid tenantId) =>
        Guid.TryParse(user.FindFirst(ClaimType)?.Value, out tenantId) && tenantId != Guid.Empty;
}
