using FleetFlow.Modules.Billing.Contracts.Profile;
using FleetFlow.Modules.Billing.Domain;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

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

        await db.SaveChangesAsync(ct);
        return BillingResult<BillingProfileDto>.Ok(profile.ToDto());
    }
}
