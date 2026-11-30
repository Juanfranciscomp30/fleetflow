namespace FleetFlow.Modules.Tenants.Contracts;

/// <summary>
/// Roles del MVP tal y como viajan en el claim <c>role</c> del JWT.
/// Los demás módulos los usan en <c>RequireRole(...)</c>. En la interfaz se muestran en español.
/// </summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Office = "Office";
    public const string Driver = "Driver";
}

/// <summary>Nombres de los claims que emite el módulo Tenants en el JWT.</summary>
public static class FleetFlowClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string TenantId = "tenant_id";
    public const string Role = "role";
}
