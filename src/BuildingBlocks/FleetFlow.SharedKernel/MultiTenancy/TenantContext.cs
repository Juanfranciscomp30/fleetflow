using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace FleetFlow.SharedKernel.MultiTenancy;

/// <summary>
/// Implementación de <see cref="ITenantContext"/> para peticiones HTTP: lee el claim <c>tenant_id</c> del JWT.
/// Solo los flujos anónimos que crean una empresa (registro) fijan el tenant a mano con <see cref="UseTenant"/>.
/// </summary>
public sealed class TenantContext(IHttpContextAccessor httpContextAccessor) : ITenantContext
{
    public const string ClaimType = "tenant_id";

    private Guid? _explicitTenantId;

    public Guid? TenantId => _explicitTenantId ?? FromClaims();

    /// <summary>Fija el tenant de esta petición. Nunca permite cambiar el que ya trae el JWT.</summary>
    public void UseTenant(Guid tenantId)
    {
        if (TenantId is { } current && current != tenantId)
        {
            throw new InvalidOperationException("La petición ya pertenece a otra empresa; no se puede cambiar de tenant.");
        }

        _explicitTenantId = tenantId;
    }

    /// <summary>La empresa solo es válida si el claim existe y es un Guid distinto de vacío.</summary>
    public static bool TryGetTenantId(ClaimsPrincipal user, out Guid tenantId) =>
        Guid.TryParse(user.FindFirst(ClaimType)?.Value, out tenantId) && tenantId != Guid.Empty;

    private Guid? FromClaims() =>
        httpContextAccessor.HttpContext?.User is { } user && TryGetTenantId(user, out var tenantId) ? tenantId : null;
}
