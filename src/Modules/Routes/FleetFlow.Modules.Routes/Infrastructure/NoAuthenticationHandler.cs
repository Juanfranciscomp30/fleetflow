using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FleetFlow.Modules.Routes.Infrastructure;

/// <summary>
/// Esquema provisional que nunca autentica a nadie (401 al desafío, 403 al prohibir).
/// Solo se activa si nadie ha configurado un esquema por defecto (hasta que se fusione el JWT de Tenants):
/// así Routes no depende de que otro módulo lo registre.
/// </summary>
internal sealed class NoAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "FleetFlow.Routes.NoAuthentication";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
        Task.FromResult(AuthenticateResult.NoResult());
}
