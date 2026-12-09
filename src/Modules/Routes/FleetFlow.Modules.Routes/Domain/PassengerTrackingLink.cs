using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Routes.Domain;

/// <summary>
/// Enlace privado de seguimiento de un pasajero para su familia (spec 021). Solo se guarda el hash SHA-256 del token:
/// el token se ve una vez al generarlo. Como mucho uno activo por pasajero.
/// </summary>
public sealed class PassengerTrackingLink : ITenantOwned
{
    /// <summary>32 bytes aleatorios en base64url sin relleno.</summary>
    public const int TokenLength = 43;

    private PassengerTrackingLink()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public Guid PassengerId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    /// <summary>Spec 028: el enlace deja de valer al acabar el curso en que se generó (00:00 de Madrid del 1 de julio).</summary>
    public DateTimeOffset ExpiresAt { get; private set; }

    /// <summary>Último día en que vale el enlace (30 de junio).</summary>
    public DateOnly ExpiresOn => SchoolYear.Today(ExpiresAt).AddDays(-1);

    public bool IsExpired(DateTimeOffset now) => now >= ExpiresAt;

    /// <summary>Crea un enlace nuevo con un token aleatorio y devuelve también el token en claro (no se guarda).</summary>
    public static (PassengerTrackingLink Link, string Token) Create(Guid tenantId, Guid passengerId, DateTimeOffset now) =>
        Create(tenantId, passengerId, now, _ => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32)));

    /// <summary>
    /// Crea un enlace nuevo cuyo token sale de <paramref name="tokenFor"/> a partir del Id del enlace (spec 025: así el servidor
    /// puede rehacerlo para el correo de aviso sin guardarlo en claro). Devuelve también el token en claro.
    /// </summary>
    public static (PassengerTrackingLink Link, string Token) Create(Guid tenantId, Guid passengerId, DateTimeOffset now, Func<Guid, string> tokenFor)
    {
        var id = Guid.CreateVersion7();
        var token = tokenFor(id);
        var link = new PassengerTrackingLink
        {
            Id = id,
            TenantId = tenantId,
            PassengerId = passengerId,
            TokenHash = Hash(token),
            CreatedAt = now,
            ExpiresAt = SchoolYear.EndOfDay(SchoolYear.EndOf(SchoolYear.Today(now))),
        };
        return (link, token);
    }

    public static string Hash(string token) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    /// <summary>Forma válida de un token: 43 caracteres base64url. Lo demás ni se busca (404 igual).</summary>
    public static bool IsWellFormed(string token) =>
        token.Length == TokenLength && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public void Revoke(DateTimeOffset now) => RevokedAt ??= now;
}