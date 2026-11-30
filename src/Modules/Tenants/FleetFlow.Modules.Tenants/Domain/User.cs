using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Identity;

namespace FleetFlow.Modules.Tenants.Domain;

/// <summary>Usuario de una empresa. Identity guarda el hash de la contraseña; el email es único en toda la plataforma.</summary>
public sealed class User : IdentityUser<Guid>, ITenantOwned
{
    public static readonly IReadOnlyList<string> ValidRoles = [Roles.Admin, Roles.Office, Roles.Driver];

    private User()
    {
    }

    /// <summary>Lo asigna el interceptor de SaveChanges desde el contexto; nunca viene del cliente.</summary>
    public Guid TenantId { get; private set; }

    public string FullName { get; private set; } = null!;

    public string Role { get; private set; } = null!;

    public static User Create(string email, string fullName, string role)
    {
        if (!ValidRoles.Contains(role))
        {
            throw new ArgumentException($"Rol no válido: {role}", nameof(role));
        }

        var normalizedEmail = email.Trim();
        return new User
        {
            Id = Guid.CreateVersion7(),
            UserName = normalizedEmail,
            Email = normalizedEmail,
            FullName = fullName.Trim(),
            Role = role,
        };
    }
}
