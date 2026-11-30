using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FleetFlow.Modules.Incidents.IntegrationTests;

/// <summary>
/// Autenticación falsa para tests: construye el usuario a partir de las cabeceras X-Test-Role, X-Test-Tenant y X-Test-User,
/// con los mismos claims que el JWT real (<c>sub</c>, <c>role</c> y <c>tenant_id</c>). Sin cabecera de rol, la petición es anónima.
/// </summary>
public sealed class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string RoleHeader = "X-Test-Role";
    public const string TenantHeader = "X-Test-Tenant";
    public const string UserHeader = "X-Test-User";
    private const string SubClaim = "sub";
    private const string RoleClaim = "role";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(RoleHeader, out var role))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        var sub = Request.Headers.TryGetValue(UserHeader, out var user) ? user.ToString() : Guid.NewGuid().ToString();
        var claims = new List<Claim>
        {
            new(SubClaim, sub),
            new(RoleClaim, role.ToString()),
        };

        if (Request.Headers.TryGetValue(TenantHeader, out var tenant))
        {
            claims.Add(new Claim("tenant_id", tenant.ToString()));
        }

        // Igual que el JWT de Tenants (MapInboundClaims = false): NameClaimType "sub" y RoleClaimType "role".
        var identity = new ClaimsIdentity(claims, SchemeName, SubClaim, RoleClaim);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
