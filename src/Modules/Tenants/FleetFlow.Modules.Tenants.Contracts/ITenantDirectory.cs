namespace FleetFlow.Modules.Tenants.Contracts;

/// <summary>Consulta que Tenants ofrece a otros módulos sobre las empresas (spec 021: nombre en la página pública).</summary>
public interface ITenantDirectory
{
    /// <summary>Nombre comercial de la empresa, o null si no existe.</summary>
    Task<string?> GetNameAsync(Guid tenantId, CancellationToken ct);

    /// <summary>Identificadores de todas las empresas, para los jobs que recorren empresa por empresa (spec 022).</summary>
    Task<IReadOnlyList<Guid>> ListIdsAsync(CancellationToken ct);
}
