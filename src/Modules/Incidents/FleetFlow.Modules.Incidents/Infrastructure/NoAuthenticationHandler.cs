using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FleetFlow.Modules.Incidents.Infrastructure;

/// <summary>
/// Esquema provisional que nunca autentica a nadie: responde 401 al desafío y 403 al prohibir.
/// Solo se activa si el host no ha configurado ningún esquema por defecto (hasta que se fusione el JWT de Tenants),
/// para que los endpoints protegidos devuelvan 401 en vez de 500.
/// </summary>
internal sealed class NoAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "FleetFlow.NoAuthentication";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());
}
