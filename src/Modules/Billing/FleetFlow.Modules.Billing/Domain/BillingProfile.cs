using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Datos fiscales del emisor de las facturas: uno por empresa (spec 004, S-7).</summary>
internal sealed class BillingProfile : ITenantOwned
{
    private BillingProfile()
    {
    }

    public Guid TenantId { get; private set; }

    public string LegalName { get; private set; } = null!;

    public string TaxId { get; private set; } = null!;

    public string Address { get; private set; } = null!;

    public string? Email { get; private set; }

    public static BillingProfile Create(Guid tenantId, string legalName, string taxId, string address, string? email)
    {
        var profile = new BillingProfile { TenantId = tenantId };
        profile.Update(legalName, taxId, address, email);
        return profile;
    }

    public void Update(string legalName, string taxId, string address, string? email)
    {
        LegalName = legalName.Trim();
        TaxId = taxId.Trim().ToUpperInvariant();
        Address = address.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
    }
}
