namespace FleetFlow.Modules.Tenants.Contracts;

/// <summary>Usuario de una empresa tal como lo ven los demás módulos.</summary>
public sealed record TenantUserInfo(Guid Id, string Email, string FullName, string Role);

/// <summary>Consultas síncronas que Tenants ofrece a otros módulos sobre los usuarios de una empresa.</summary>
public interface ITenantUserDirectory
{
    /// <summary>Usuario de la empresa del usuario actual (JWT), o null si no existe o es de otra empresa.</summary>
    Task<TenantUserInfo?> FindInCurrentTenantAsync(Guid userId, CancellationToken ct);

    /// <summary>
    /// Usuarios de la empresa indicada con el rol dado. Para procesos sin petición HTTP (jobs, Outbox),
    /// que reciben la empresa de un evento de integración y nunca del cliente.
    /// </summary>
    /// <remarks>Dentro de una petición autenticada solo admite la empresa del propio usuario; con otra, lanza InvalidOperationException.</remarks>
    Task<IReadOnlyList<TenantUserInfo>> ListByRoleAsync(Guid tenantId, string role, CancellationToken ct);
}
