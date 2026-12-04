using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

using FleetFlow.Modules.Routes.Domain;

using Microsoft.Extensions.Configuration;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Tokens de los enlaces de seguimiento (spec 021 y 025). El token es HMAC-SHA256(secreto, Id del enlace) en base64url
/// (43 caracteres): en BD sigue guardándose solo su hash, y quien tenga la BD pero no el secreto no puede rehacerlo.
/// El servidor sí puede, para poner el enlace de cada familia en el correo de aviso de retraso.
/// Secreto: <c>Routes:TrackingLinks:Secret</c> o, si no está, <c>Jwt:SigningKey</c> (siempre existe en producción).
/// Sin ninguno, el token es aleatorio y no se puede rehacer (el correo va sin enlace).
/// </summary>
internal sealed class TrackingTokens(IConfiguration configuration)
{
    private const string Purpose = "fleetflow:routes:tracking-link:v1:";

    private readonly byte[]? _key = KeyFrom(configuration["Routes:TrackingLinks:Secret"] ?? configuration["Jwt:SigningKey"]);

    public (PassengerTrackingLink Link, string Token) Create(Guid tenantId, Guid passengerId, DateTimeOffset now) =>
        _key is null
            ? PassengerTrackingLink.Create(tenantId, passengerId, now)
            : PassengerTrackingLink.Create(tenantId, passengerId, now, TokenFor);

    /// <summary>Rehace el token del enlace; null si no se puede (enlace aleatorio, de antes de la spec 025, o secreto cambiado).</summary>
    public string? Rebuild(PassengerTrackingLink link)
    {
        if (_key is null)
        {
            return null;
        }

        var token = TokenFor(link.Id);
        return PassengerTrackingLink.Hash(token) == link.TokenHash ? token : null;
    }

    private string TokenFor(Guid linkId) =>
        Base64Url.EncodeToString(HMACSHA256.HashData(_key!, Encoding.UTF8.GetBytes(Purpose + linkId.ToString("N"))));

    private static byte[]? KeyFrom(string? secret) =>
        string.IsNullOrWhiteSpace(secret) ? null : SHA256.HashData(Encoding.UTF8.GetBytes(Purpose + secret));
}