using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Tenants.Infrastructure;

public sealed class TenantsDbContext(DbContextOptions<TenantsDbContext> options, ITenantContext tenantContext) : DbContext(options)
{
    public Guid? CurrentTenantId => tenantContext.TenantId;
}
