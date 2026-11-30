using System.ComponentModel.DataAnnotations;

namespace FleetFlow.Modules.Tenants.Auth;

/// <summary>
/// Configuración del JWT (sección <c>Jwt</c>). La clave nunca va en appsettings:
/// user-secrets o parámetro de Aspire en local, variable de entorno o secreto en despliegue.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    [Required(ErrorMessage = "Falta Jwt:SigningKey (user-secrets, parámetro de Aspire o variable Jwt__SigningKey).")]
    [MinLength(32, ErrorMessage = "Jwt:SigningKey debe tener al menos 32 caracteres (HS256).")]
    public string SigningKey { get; set; } = null!;

    public string Issuer { get; set; } = "fleetflow";

    public string Audience { get; set; } = "fleetflow";

    [Range(1, 24 * 60)]
    public int LifetimeMinutes { get; set; } = 60;
}
