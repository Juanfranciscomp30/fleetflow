namespace FleetFlow.Modules.Tenants.Domain;

/// <summary>Empresa cliente de FleetFlow. Es la raíz del aislamiento: no lleva TenantId porque es el tenant.</summary>
public sealed class Tenant
{
    private Tenant()
    {
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>CIF normalizado. Único en toda la plataforma.</summary>
    public string TaxId { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    public static Tenant Create(string name, string taxId, DateTimeOffset now) => new()
    {
        Id = Guid.CreateVersion7(),
        Name = name.Trim(),
        TaxId = Domain.TaxId.Normalize(taxId),
        CreatedAt = now,
    };
}
