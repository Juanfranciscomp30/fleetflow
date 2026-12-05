using FleetFlow.Modules.Billing.Application;
using FleetFlow.Modules.Billing.Domain;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetFlow.Modules.Billing.Infrastructure.Persistence;

internal sealed class BillingProfileConfiguration : IEntityTypeConfiguration<BillingProfile>
{
    public void Configure(EntityTypeBuilder<BillingProfile> builder)
    {
        builder.ToTable("profiles");
        builder.HasKey(p => p.TenantId);
        builder.Property(p => p.TenantId).ValueGeneratedNever();
        builder.Property(p => p.LegalName).HasMaxLength(BillingValidator.MaxNameLength).IsRequired();
        builder.Property(p => p.TaxId).HasMaxLength(BillingValidator.MaxTaxIdLength).IsRequired();
        builder.Property(p => p.Address).HasMaxLength(BillingValidator.MaxAddressLength).IsRequired();
        builder.Property(p => p.Email).HasMaxLength(BillingValidator.MaxEmailLength);
    }
}

internal sealed class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.ToTable("customers");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).HasMaxLength(BillingValidator.MaxNameLength).IsRequired();
        builder.Property(c => c.NormalizedName).HasMaxLength(BillingValidator.MaxNameLength).IsRequired();
        builder.Property(c => c.TaxId).HasMaxLength(BillingValidator.MaxTaxIdLength);
        builder.Property(c => c.Email).HasMaxLength(BillingValidator.MaxEmailLength).IsRequired();
        builder.Property(c => c.Address).HasMaxLength(BillingValidator.MaxAddressLength);

        // Las tarifas viven dentro del cliente: columna jsonb, se reemplazan enteras al editar.
        builder.OwnsMany(c => c.Tariffs, t => t.ToJson("tariffs"));

        builder.HasIndex(c => new { c.TenantId, c.NormalizedName }).IsUnique();
    }
}

internal sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("invoices");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Number).HasMaxLength(20).IsRequired();
        builder.Property(i => i.IssuerName).HasMaxLength(BillingValidator.MaxNameLength).IsRequired();
        builder.Property(i => i.IssuerTaxId).HasMaxLength(BillingValidator.MaxTaxIdLength).IsRequired();
        builder.Property(i => i.IssuerAddress).HasMaxLength(BillingValidator.MaxAddressLength).IsRequired();
        builder.Property(i => i.IssuerEmail).HasMaxLength(BillingValidator.MaxEmailLength);
        builder.Property(i => i.CustomerName).HasMaxLength(BillingValidator.MaxNameLength).IsRequired();
        builder.Property(i => i.CustomerTaxId).HasMaxLength(BillingValidator.MaxTaxIdLength);
        builder.Property(i => i.CustomerAddress).HasMaxLength(BillingValidator.MaxAddressLength);
        builder.Property(i => i.CustomerEmail).HasMaxLength(BillingValidator.MaxEmailLength).IsRequired();
        builder.Property(i => i.Subtotal).HasPrecision(12, 2);
        builder.Property(i => i.VatRate).HasPrecision(5, 4);
        builder.Property(i => i.VatAmount).HasPrecision(12, 2);
        builder.Property(i => i.Total).HasPrecision(12, 2);

        builder.OwnsMany(i => i.Lines, l => l.ToJson("lines"));

        // Una factura por cliente y mes (idempotencia, S-4) y número único por empresa (S-3).
        // Las facturas de presupuestos (spec 024) quedan fuera: un cliente puede tener la mensual y varias de servicios.
        builder.HasIndex(i => new { i.TenantId, i.CustomerId, i.Year, i.Month }).IsUnique().HasFilter("\"QuoteId\" IS NULL");
        builder.HasIndex(i => new { i.TenantId, i.Number }).IsUnique();
        builder.HasIndex(i => i.QuoteId).IsUnique().HasFilter("\"QuoteId\" IS NOT NULL");
    }
}

internal sealed class QuoteConfiguration : IEntityTypeConfiguration<Quote>
{
    public void Configure(EntityTypeBuilder<Quote> builder)
    {
        builder.ToTable("quotes");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedNever();
        builder.Property(q => q.CustomerName).HasMaxLength(BillingValidator.MaxNameLength).IsRequired();
        builder.Property(q => q.Number).HasMaxLength(20);
        builder.Property(q => q.Origin).HasMaxLength(BillingValidator.MaxPlaceLength).IsRequired();
        builder.Property(q => q.Destination).HasMaxLength(BillingValidator.MaxPlaceLength).IsRequired();
        builder.Property(q => q.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(q => q.VatRate).HasPrecision(5, 2);
        builder.Property(q => q.Subtotal).HasPrecision(12, 2);
        builder.Property(q => q.VatAmount).HasPrecision(12, 2);
        builder.Property(q => q.Total).HasPrecision(12, 2);
        builder.Property(q => q.IssuerName).HasMaxLength(BillingValidator.MaxNameLength);
        builder.Property(q => q.IssuerTaxId).HasMaxLength(BillingValidator.MaxTaxIdLength);
        builder.Property(q => q.IssuerAddress).HasMaxLength(BillingValidator.MaxAddressLength);
        builder.Property(q => q.IssuerEmail).HasMaxLength(BillingValidator.MaxEmailLength);
        builder.Property(q => q.CustomerTaxId).HasMaxLength(BillingValidator.MaxTaxIdLength);
        builder.Property(q => q.CustomerAddress).HasMaxLength(BillingValidator.MaxAddressLength);
        builder.Property(q => q.CustomerEmail).HasMaxLength(BillingValidator.MaxEmailLength);

        builder.OwnsMany(q => q.Lines, l => l.ToJson("lines"));
        builder.Property(q => q.Version).IsRowVersion();

        // Serie P-AAAA-NNNN sin duplicados por empresa (spec 024, CA-7).
        builder.HasIndex(q => new { q.TenantId, q.Number }).IsUnique().HasFilter("\"Number\" IS NOT NULL");
        builder.HasIndex(q => new { q.TenantId, q.CreatedAt });
    }
}
