using System.Text;
using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.Modules.Tenants.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FleetFlow.Modules.Tenants.Auth;

internal sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Emite el JWT HS256 con los claims mínimos: sub, email, tenant_id y role.</summary>
internal sealed class JwtTokenIssuer(IOptions<JwtOptions> options, TimeProvider timeProvider)
{
    private readonly JsonWebTokenHandler _handler = new();

    public AccessToken Issue(User user)
    {
        var jwt = options.Value;
        // Segundos enteros: iat y exp del JWT no llevan fracciones.
        var now = DateTimeOffset.FromUnixTimeSeconds(timeProvider.GetUtcNow().ToUnixTimeSeconds());
        var expiresAt = now.AddMinutes(jwt.LifetimeMinutes);

        var token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = jwt.Issuer,
            Audience = jwt.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiresAt.UtcDateTime,
            Claims = new Dictionary<string, object>
            {
                [FleetFlowClaims.UserId] = user.Id.ToString(),
                [FleetFlowClaims.Email] = user.Email!,
                [FleetFlowClaims.TenantId] = user.TenantId.ToString(),
                [FleetFlowClaims.Role] = user.Role,
            },
            SigningCredentials = new SigningCredentials(CreateKey(jwt.SigningKey), SecurityAlgorithms.HmacSha256),
        });

        return new AccessToken(token, expiresAt);
    }

    public static SymmetricSecurityKey CreateKey(string signingKey) => new(Encoding.UTF8.GetBytes(signingKey));
}
