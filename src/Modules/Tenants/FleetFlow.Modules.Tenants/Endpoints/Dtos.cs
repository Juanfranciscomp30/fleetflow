using FleetFlow.Modules.Tenants.Domain;

namespace FleetFlow.Modules.Tenants.Endpoints;

// Peticiones: todos los campos son opcionales en el JSON para poder devolver 400 con errores por campo.
// Ninguna lleva TenantId: la empresa sale siempre del JWT (CA-16).
internal sealed record RegisterTenantRequest(string? CompanyName, string? TaxId, string? AdminEmail, string? AdminPassword, string? AdminFullName);
internal sealed record LoginRequest(string? Email, string? Password);
internal sealed record CreateUserRequest(string? Email, string? Password, string? FullName, string? Role);

// Respuestas.
internal sealed record RegisterTenantResponse(Guid TenantId, Guid AdminUserId);
internal sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);
internal sealed record CreateUserResponse(Guid UserId);
internal sealed record MeResponse(Guid UserId, string Email, string FullName, string Role, Guid TenantId, string CompanyName);
internal sealed record UserDto(Guid Id, string Email, string FullName, string Role);

internal static class UserMappings
{
    public static UserDto ToDto(this User user) => new(user.Id, user.Email!, user.FullName, user.Role);
}
