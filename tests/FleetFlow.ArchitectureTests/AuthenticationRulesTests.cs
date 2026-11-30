using System.Reflection;
using System.Security.Claims;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;

namespace FleetFlow.ArchitectureTests;

/// <summary>Spec 013 · Los módulos se autentican solo a través de Tenants y del SharedKernel.</summary>
public class AuthenticationRulesTests
{
    private static IEnumerable<Type> ModuleTypes() =>
        Modules.All.SelectMany(m => new[] { m.Implementation, m.Contracts }).SelectMany(SafeTypes);

    [Fact]
    public void CA1_ningun_modulo_implementa_su_propio_ITenantContext()
    {
        var offenders = ModuleTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ITenantContext).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0, $"Usa TenantContext del SharedKernel en lugar de: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void CA2_ningun_modulo_define_su_propio_esquema_de_autenticacion()
    {
        var offenders = ModuleTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && DerivesFromGeneric(t, typeof(AuthenticationHandler<>)))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0, $"La autenticación es el JWT de Tenants; sobran: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void CA3_los_roles_solo_se_definen_en_Tenants_Contracts()
    {
        var roles = ModuleTypes()
            .Where(t => t is { IsAbstract: true, IsSealed: true } && t.Name.EndsWith("Roles", StringComparison.Ordinal))
            .Select(t => t.FullName)
            .ToList();

        Assert.Equal(["FleetFlow.Modules.Tenants.Contracts.Roles"], roles);
    }

    [Theory]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("acme")]
    public void CA4_un_tenant_id_vacio_o_no_valido_cuenta_como_sin_empresa(string claim)
    {
        var http = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(TenantContext.ClaimType, claim)], "Test")),
        };

        var context = new TenantContext(new HttpContextAccessor { HttpContext = http });

        Assert.Null(context.TenantId);
    }

    private static bool DerivesFromGeneric(Type type, Type generic)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == generic)
            {
                return true;
            }
        }

        return false;
    }

    private static IEnumerable<Type> SafeTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
    }
}
