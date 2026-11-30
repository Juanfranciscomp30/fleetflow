using FleetFlow.Modules.Tenants.Contracts;
using Microsoft.AspNetCore.Http;

namespace FleetFlow.Modules.Routes.Infrastructure;

/// <summary>Usuario de la petición: su Id (claim <c>sub</c>) y si solo es conductor.</summary>
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor)
{
    public Guid? UserId =>
        Guid.TryParse(httpContextAccessor.HttpContext?.User.FindFirst("sub")?.Value, out var id) ? id : null;

    /// <summary>Conductor sin rol de gestión: solo ve y opera lo que tiene asignado.</summary>
    public bool IsDriverOnly
    {
        get
        {
            var user = httpContextAccessor.HttpContext?.User;
            return user is not null
                && user.IsInRole(Roles.Driver)
                && !user.IsInRole(Roles.Admin)
                && !user.IsInRole(Roles.Office);
        }
    }
}
