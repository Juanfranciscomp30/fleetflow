using Microsoft.AspNetCore.Authorization;

namespace FleetFlow.SharedKernel.MultiTenancy;

public static class TenantAuthorizationExtensions
{
    /// <summary>Exige que el usuario pertenezca a una empresa: claim <c>tenant_id</c> con un Guid distinto de vacío.</summary>
    public static AuthorizationPolicyBuilder RequireTenant(this AuthorizationPolicyBuilder policy) =>
        policy.RequireAssertion(context => TenantContext.TryGetTenantId(context.User, out _));
}
