using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FleetFlow.SharedKernel.MultiTenancy;

/// <summary>
/// Aislamiento en escritura: al insertar una entidad <see cref="ITenantOwned"/> le asigna el tenant del contexto,
/// y rechaza insertarla en otra empresa o cambiarle el <c>TenantId</c> después.
/// </summary>
public sealed class TenantSaveChangesInterceptor(ITenantContext tenantContext) : SaveChangesInterceptor
{
    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        ApplyTenant(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        ApplyTenant(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    private void ApplyTenant(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        foreach (var entry in context.ChangeTracker.Entries<ITenantOwned>())
        {
            var tenantId = entry.Property(nameof(ITenantOwned.TenantId));

            switch (entry.State)
            {
                case EntityState.Added:
                    var current = (Guid)tenantId.CurrentValue!;
                    var expected = tenantContext.TenantId
                        ?? throw new InvalidOperationException($"No hay empresa en contexto para crear {entry.Metadata.ClrType.Name}.");
                    if (current != Guid.Empty && current != expected)
                    {
                        throw new InvalidOperationException($"No se puede crear {entry.Metadata.ClrType.Name} en otra empresa.");
                    }

                    tenantId.CurrentValue = expected;
                    break;

                case EntityState.Modified when tenantId.IsModified && !Equals(tenantId.OriginalValue, tenantId.CurrentValue):
                    throw new InvalidOperationException($"El TenantId de {entry.Metadata.ClrType.Name} no se puede cambiar.");
            }
        }
    }
}
