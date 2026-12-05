using FleetFlow.Modules.Incidents.Domain;
using FleetFlow.Modules.Incidents.Infrastructure.Outbox;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FleetFlow.Modules.Incidents.Infrastructure.Persistence;

internal sealed class IncidentConfiguration : IEntityTypeConfiguration<Incident>
{
    public void Configure(EntityTypeBuilder<Incident> builder)
    {
        builder.ToTable("incidents");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.Type).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(20);
        builder.Property(i => i.Title).HasMaxLength(Incident.MaxTitleLength).IsRequired();
        builder.Property(i => i.Description).HasMaxLength(Incident.MaxDescriptionLength);
        builder.Property(i => i.ReportedBy).HasMaxLength(100).IsRequired();

        // Concurrencia optimista con la columna de sistema xmin: dos cambios de estado a la vez no pueden pisarse.
        builder.Property<uint>("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();

        // Listado de la empresa por fecha (y filtrado por estado).
        builder.HasIndex(i => new { i.TenantId, i.ReportedAt });

        builder.HasMany(i => i.History)
            .WithOne()
            .HasForeignKey("IncidentId")
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(i => i.History).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

internal sealed class IncidentStatusChangeConfiguration : IEntityTypeConfiguration<IncidentStatusChange>
{
    public void Configure(EntityTypeBuilder<IncidentStatusChange> builder)
    {
        builder.ToTable("incident_status_changes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.From).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.To).HasConversion<string>().HasMaxLength(20);
        builder.Property(c => c.Comment).HasMaxLength(Incident.MaxCommentLength);
        builder.Property(c => c.ChangedBy).HasMaxLength(100).IsRequired();
    }
}

internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("outbox_messages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Type).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Content).IsRequired();
        builder.Property(m => m.Error).HasMaxLength(2000);

        // El procesador solo busca los pendientes.
        builder.HasIndex(m => m.OccurredAt).HasFilter("\"ProcessedAt\" IS NULL");
    }
}

internal sealed class IncidentFamilyNoticeConfiguration : IEntityTypeConfiguration<IncidentFamilyNotice>
{
    public void Configure(EntityTypeBuilder<IncidentFamilyNotice> builder)
    {
        builder.ToTable("incident_family_notices");
        builder.HasKey(n => n.Id);
        builder.Property(n => n.Id).ValueGeneratedNever();
        builder.Property(n => n.Message).HasMaxLength(IncidentFamilyNotice.MaxMessageLength).IsRequired();
        builder.Property(n => n.SentBy).HasMaxLength(100).IsRequired();

        // Antirráfaga: último aviso de la incidencia.
        builder.HasIndex(n => new { n.IncidentId, n.SentAt });
        builder.HasOne<Incident>().WithMany().HasForeignKey(n => n.IncidentId).OnDelete(DeleteBehavior.Cascade);
    }
}