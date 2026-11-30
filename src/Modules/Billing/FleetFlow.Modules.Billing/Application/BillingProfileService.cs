using FleetFlow.Modules.Billing.Contracts.Profile;
using FleetFlow.Modules.Billing.Domain;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>Casos de uso del perfil de facturación (datos fiscales del emisor).</summary>
internal sealed class BillingProfileService(BillingDbContext db)
{
    public async Task<BillingProfileDto?> GetAsync(CancellationToken ct) =>
        (await db.Profiles.AsNoTracking().FirstOrDefaultAsync(ct))?.ToDto();

    public async Task<BillingResult<BillingProfileDto>> SaveAsync(SaveBillingProfileRequest request, CancellationToken ct)
    {
        var errors = BillingValidator.Validate(request);
        if (errors.Count > 0)
        {
            return BillingResult<BillingProfileDto>.Invalid(errors);
        }

        var tenantId = db.CurrentTenantId ?? throw new InvalidOperationException("No hay empresa en el contexto.");
        var profile = await db.Profiles.FirstOrDefaultAsync(ct);
        if (profile is null)
        {
            profile = BillingProfile.Create(tenantId, request.LegalName!, request.TaxId!, request.Address!, request.Email);
            db.Profiles.Add(profile);
        }
        else
        {
            profile.Update(request.LegalName!, request.TaxId!, request.Address!, request.Email);
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dos primeros guardados a la vez: el otro ya creó el perfil, así que este se convierte en una edición.
            db.ChangeTracker.Clear();
            profile = await db.Profiles.FirstAsync(ct);
            profile.Update(request.LegalName!, request.TaxId!, request.Address!, request.Email);
            await db.SaveChangesAsync(ct);
        }

        return BillingResult<BillingProfileDto>.Ok(profile.ToDto());
    }
}
