using FleetFlow.SharedKernel.MultiTenancy;

namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Cliente al que factura la empresa, con las tarifas que tiene contratadas.</summary>
internal sealed class Customer : ITenantOwned
{
    private Customer()
    {
    }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>Nombre en minúsculas: la unicidad por empresa no distingue mayúsculas.</summary>
    public string NormalizedName { get; private set; } = null!;

    public string? TaxId { get; private set; }

    public string Email { get; private set; } = null!;

    public string? Address { get; private set; }

    public List<Tariff> Tariffs { get; private set; } = [];

    public static Customer Create(Guid tenantId, string name, string? taxId, string email, string? address, IEnumerable<Tariff> tariffs)
    {
        var customer = new Customer { Id = Guid.CreateVersion7(), TenantId = tenantId };
        customer.Update(name, taxId, email, address, tariffs);
        return customer;
    }

    public static string Normalize(string name) => name.Trim().ToLowerInvariant();

    public void Update(string name, string? taxId, string email, string? address, IEnumerable<Tariff> tariffs)
    {
        Name = name.Trim();
        NormalizedName = Normalize(name);
        TaxId = string.IsNullOrWhiteSpace(taxId) ? null : taxId.Trim().ToUpperInvariant();
        Email = email.Trim();
        Address = string.IsNullOrWhiteSpace(address) ? null : address.Trim();
        Tariffs = tariffs.Select(t => t with { Description = t.Description.Trim() }).ToList();
    }
}
