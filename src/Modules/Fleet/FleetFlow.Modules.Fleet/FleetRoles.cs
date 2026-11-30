namespace FleetFlow.Modules.Fleet;

/// <summary>
/// Roles con acceso a la gestión de flota. Provisional: cuando Tenants publique sus constantes de rol
/// en Tenants.Contracts, se usan las suyas y se borra esta clase.
/// </summary>
internal static class FleetRoles
{
    public const string Admin = "admin";
    public const string Office = "oficina";
}
