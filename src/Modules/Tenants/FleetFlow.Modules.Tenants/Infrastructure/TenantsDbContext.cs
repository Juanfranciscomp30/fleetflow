using FleetFlow.Modules.Tenants.Domain;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Tenants.Infrastructure;

/// <summary>Persistencia del módulo Tenants en el esquema <c>tenants</c>. Los usuarios se filtran por empresa.</summary>
public sealed class TenantsDbContext(DbContextOptions<TenantsDbContext> options, ITenantContext tenantContext)
    : IdentityUserContext<User, Guid>(options), ITenantDbContext
{
    public const string Schema = "tenants";
    public const string TaxIdIndex = "ix_tenants_tax_id";
    public const string EmailIndex = "ix_users_normalized_email";
    public const string UserNameIndex = "ix_users_normalized_user_name";

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public Guid? CurrentTenantId => tenantContext.TenantId;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Tenant>(tenant =>
        {
            tenant.ToTable("tenants");
            tenant.HasKey(t => t.Id);
            tenant.Property(t => t.Name).HasMaxLength(200).IsRequired();
            tenant.Property(t => t.TaxId).HasMaxLength(9).IsRequired();
            tenant.HasIndex(t => t.TaxId).IsUnique().HasDatabaseName(TaxIdIndex);
        });

        modelBuilder.Entity<User>(user =>
        {
            user.ToTable("users");
            user.Property(u => u.FullName).HasMaxLength(200).IsRequired();
            user.Property(u => u.Role).HasMaxLength(20).IsRequired();
            user.HasOne<Tenant>().WithMany().HasForeignKey(u => u.TenantId).OnDelete(DeleteBehavior.Restrict);
            user.HasIndex(u => u.TenantId);

            // El email es único en toda la plataforma (el login no pide empresa). Lo garantiza la base de datos,
            // porque las comprobaciones de Identity pasan por el filtro de empresa y no ven otras empresas.
            user.HasIndex(u => u.NormalizedEmail).IsUnique().HasDatabaseName(EmailIndex);
            user.HasIndex(u => u.NormalizedUserName).IsUnique().HasDatabaseName(UserNameIndex);
        });

        modelBuilder.Entity<IdentityUserClaim<Guid>>().ToTable("user_claims");
        modelBuilder.Entity<IdentityUserLogin<Guid>>().ToTable("user_logins");
        modelBuilder.Entity<IdentityUserToken<Guid>>().ToTable("user_tokens");

        modelBuilder.ApplyTenantQueryFilters(this);
    }
}
