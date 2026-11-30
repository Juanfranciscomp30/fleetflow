using FleetFlow.Modules.Tenants.Infrastructure;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.ArchitectureTests;

/// <summary>Spec 01 · Transversal: toda entidad de empresa tiene filtro global por TenantId.</summary>
public sealed class TenantFilterTests
{
    [Fact]
    public void Toda_entidad_ITenantOwned_de_Tenants_tiene_filtro_global()
    {
        // Construir el modelo no abre conexión con la base de datos.
        var options = new DbContextOptionsBuilder<TenantsDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only")
            .Options;
        using var db = new TenantsDbContext(options, new FakeTenantContext());

        var tenantOwned = db.Model.GetEntityTypes()
            .Where(t => typeof(ITenantOwned).IsAssignableFrom(t.ClrType))
            .ToList();
        var sinFiltro = tenantOwned
            .Where(t => !t.GetDeclaredQueryFilters().Any())
            .Select(t => t.ClrType.Name)
            .ToList();

        Assert.Contains(tenantOwned, t => t.ClrType.Name == "User");
        Assert.Empty(sinFiltro);
    }

    private sealed class FakeTenantContext : ITenantContext
    {
        public Guid? TenantId { get; } = Guid.Parse("11111111-1111-1111-1111-111111111111");
    }
}
