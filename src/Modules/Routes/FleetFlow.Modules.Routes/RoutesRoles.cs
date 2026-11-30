namespace FleetFlow.Modules.Routes;

/// <summary>
/// Roles tal como llegan en el claim <c>role</c> del JWT de Tenants. Provisional: cuando Tenants publique
/// sus constantes en Tenants.Contracts, se usan las suyas y se borra esta clase.
/// </summary>
internal static class RoutesRoles
{
    public const string Admin = "Admin";
    public const string Office = "Office";
    public const string Driver = "Driver";
}
