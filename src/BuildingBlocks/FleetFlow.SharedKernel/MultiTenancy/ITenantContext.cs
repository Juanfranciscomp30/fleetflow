namespace FleetFlow.SharedKernel.MultiTenancy;

/// <summary>Empresa (tenant) del usuario actual. Sale del claim <c>tenant_id</c> del JWT; nunca del cliente.</summary>
public interface ITenantContext
{
    /// <summary>Null si la petición no está autenticada o el usuario no pertenece a ninguna empresa.</summary>
    Guid? TenantId { get; }
}
