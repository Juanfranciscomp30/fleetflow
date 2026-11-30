namespace FleetFlow.Modules.Fleet;

// VIOLACIÓN INTENCIONADA (fase roja de la spec 000): Fleet usa la implementación de Tenants.
internal static class TenantLookup
{
    public static string TenantsModuleName => new FleetFlow.Modules.Tenants.TenantsModule().Name;
}
