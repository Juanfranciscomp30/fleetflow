namespace FleetFlow.Modules.Incidents;

/// <summary>Roles del JWT (claim <c>role</c>). Provisional: cuando Tenants publique sus constantes en Tenants.Contracts, se usan las suyas.</summary>
internal static class IncidentsRoles
{
    public const string Admin = "Admin";
    public const string Office = "Office";
    public const string Driver = "Driver";
}
