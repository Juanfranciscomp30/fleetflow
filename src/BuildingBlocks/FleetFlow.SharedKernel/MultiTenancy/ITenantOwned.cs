namespace FleetFlow.SharedKernel.MultiTenancy;

/// <summary>Entidad de negocio que pertenece a una empresa. Lleva filtro global por <see cref="TenantId"/>.</summary>
public interface ITenantOwned
{
    Guid TenantId { get; }
}
