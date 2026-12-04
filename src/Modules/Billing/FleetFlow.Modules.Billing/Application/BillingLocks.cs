using FleetFlow.Modules.Billing.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>
/// Bloqueos de PostgreSQL (<c>pg_advisory_xact_lock</c>) que serializan la numeración de una empresa dentro de la
/// transacción en curso: así las series no tienen huecos ni duplicados aunque haya varias peticiones o instancias.
/// </summary>
internal static class BillingLocks
{
    /// <summary>Serie de facturas AAAA-NNNN (generación mensual y facturas de presupuestos).</summary>
    public static Task LockInvoiceSeriesAsync(this BillingDbContext db, Guid tenantId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({tenantId.ToString()}, 0))", ct);

    /// <summary>Serie de presupuestos P-AAAA-NNNN (spec 024).</summary>
    public static Task LockQuoteSeriesAsync(this BillingDbContext db, Guid tenantId, CancellationToken ct) =>
        db.Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"quotes:" + tenantId}, 0))", ct);
}
