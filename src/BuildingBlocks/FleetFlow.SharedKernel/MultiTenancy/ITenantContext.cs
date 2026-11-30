namespace FleetFlow.SharedKernel.MultiTenancy;

/// <summary>
/// Empresa (tenant) de la petición en curso. Sale siempre del claim <c>tenant_id</c> del JWT,
/// nunca de un dato enviado por el cliente. Es <c>null</c> en peticiones anónimas.
/// </summary>
public interface ITenantContext
{
    Guid? TenantId { get; }
}
