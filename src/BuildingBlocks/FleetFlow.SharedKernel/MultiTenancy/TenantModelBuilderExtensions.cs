using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace FleetFlow.SharedKernel.MultiTenancy;

/// <summary>DbContext de un módulo que filtra por empresa. Expone el tenant actual para el filtro global.</summary>
public interface ITenantDbContext
{
    Guid? CurrentTenantId { get; }
}

public static class TenantModelBuilderExtensions
{
    /// <summary>
    /// Aislamiento en lectura: añade a toda entidad <see cref="ITenantOwned"/> del modelo el filtro global
    /// <c>e.TenantId == context.CurrentTenantId</c>. Llamar al final de <c>OnModelCreating</c> con <c>this</c>.
    /// </summary>
    /// <remarks>
    /// El filtro referencia el propio DbContext (no un valor capturado): EF Core lo sustituye en cada consulta
    /// por la instancia actual, así que el modelo cacheado sirve para cualquier empresa.
    /// </remarks>
    public static ModelBuilder ApplyTenantQueryFilters<TContext>(this ModelBuilder modelBuilder, TContext context)
        where TContext : DbContext, ITenantDbContext
    {
        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => t.BaseType is null && typeof(ITenantOwned).IsAssignableFrom(t.ClrType)))
        {
            var entity = Expression.Parameter(entityType.ClrType, "e");
            var tenantId = Expression.Convert(
                Expression.Property(entity, nameof(ITenantOwned.TenantId)), typeof(Guid?));
            var currentTenantId = Expression.Property(
                Expression.Constant(context, typeof(TContext)), nameof(ITenantDbContext.CurrentTenantId));

            var filter = Expression.Lambda(Expression.Equal(tenantId, currentTenantId), entity);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(filter);
        }

        return modelBuilder;
    }
}
