using Microsoft.EntityFrameworkCore;

namespace FleetFlow.SharedKernel.Messaging;

public static class OutboxModelBuilderExtensions
{
    /// <summary>Añade la tabla <c>outbox_messages</c> al esquema por defecto del DbContext del módulo.</summary>
    public static ModelBuilder AddOutbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(b =>
        {
            b.ToTable("outbox_messages");
            b.HasKey(m => m.Id);
            b.Property(m => m.Id).HasColumnName("id").ValueGeneratedNever();
            b.Property(m => m.Type).HasColumnName("type").HasMaxLength(500).IsRequired();
            b.Property(m => m.Content).HasColumnName("content").HasColumnType("jsonb").IsRequired();
            b.Property(m => m.OccurredAt).HasColumnName("occurred_at");
            b.Property(m => m.ProcessedAt).HasColumnName("processed_at");
            b.Property(m => m.Attempts).HasColumnName("attempts");
            b.Property(m => m.Error).HasColumnName("error").HasMaxLength(2000);

            // El procesador solo busca los pendientes, por orden de llegada.
            b.HasIndex(m => m.OccurredAt).HasFilter("processed_at IS NULL").HasDatabaseName("ix_outbox_messages_pending");
        });

        return modelBuilder;
    }
}
