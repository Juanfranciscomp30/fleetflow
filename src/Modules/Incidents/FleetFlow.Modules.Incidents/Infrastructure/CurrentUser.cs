using Microsoft.AspNetCore.Http;

namespace FleetFlow.Modules.Incidents.Infrastructure;

/// <summary>Usuario de la petición: su <c>sub</c> y si solo puede ver lo suyo (conductor sin rol de oficina).</summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor)
{
    private const string SubClaim = "sub";

    public string Id =>
        httpContextAccessor.HttpContext?.User.FindFirst(SubClaim)?.Value
        ?? throw new InvalidOperationException("Usuario sin claim sub: el endpoint debe exigir autenticación.");

    /// <summary>True si es conductor y no es Admin ni Office: solo ve y reporta incidencias propias.</summary>
    public bool OnlySeesOwn =>
        httpContextAccessor.HttpContext?.User is { } user
        && user.IsInRole(IncidentsRoles.Driver)
        && !user.IsInRole(IncidentsRoles.Admin)
        && !user.IsInRole(IncidentsRoles.Office);
}
