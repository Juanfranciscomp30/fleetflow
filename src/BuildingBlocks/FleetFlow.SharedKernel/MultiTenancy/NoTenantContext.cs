namespace FleetFlow.SharedKernel.MultiTenancy;

/// <summary>
/// Contexto sin empresa para los DbContext creados fuera de una petición HTTP (fábricas de diseño de <c>dotnet ef</c>).
/// Con él, los filtros globales no devuelven datos de ninguna empresa.
/// </summary>
public sealed class NoTenantContext : ITenantContext
{
    public static readonly NoTenantContext Instance = new();

    private NoTenantContext()
    {
    }

    public Guid? TenantId => null;
}
