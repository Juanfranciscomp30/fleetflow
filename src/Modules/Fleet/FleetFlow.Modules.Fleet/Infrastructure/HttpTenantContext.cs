using System.Security.Claims;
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
        httpContextAccessor.HttpContext is { } context && TryGetTenantId(context.User, out var tenantId) ? tenantId : null;

    /// <summary>La empresa solo es válida si el claim existe y es un Guid distinto de vacío.</summary>
    public static bool TryGetTenantId(ClaimsPrincipal user, out Guid tenantId) =>
        Guid.TryParse(user.FindFirst(ClaimType)?.Value, out tenantId) && tenantId != Guid.Empty;
}
