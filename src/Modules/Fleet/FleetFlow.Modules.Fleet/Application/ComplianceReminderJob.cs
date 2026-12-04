using System.Security.Cryptography;
using System.Text;

using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Domain;
using FleetFlow.Modules.Fleet.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Messaging;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using Npgsql;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>
/// Job recurrente de Hangfire (spec 022, CA-6): cada día a las 07:00 (Madrid) busca, empresa por empresa,
/// los documentos que caducan dentro de 30, 7 o 0 días y publica por el Outbox un único evento por empresa
/// con todos ellos. Notifications lo convierte en un correo para cada Admin. Sin documentos, no hay evento.
/// </summary>
internal sealed class ComplianceReminderJob(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<ComplianceReminderJob> logger)
{
    public const string RecurringJobId = "fleet:compliance-reminders";
    public const string Cron = "0 7 * * *";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var today = FleetClock.Today(timeProvider);
        var dates = ComplianceRules.ReminderDays.Select(days => today.AddDays(days)).ToArray();

        List<Guid> tenants;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            // Único sitio que mira todas las empresas a la vez: solo sus identificadores.
            tenants = await scope.ServiceProvider.GetRequiredService<FleetDbContext>().ComplianceDocuments
                .IgnoreQueryFilters()
                .Where(d => d.DeletedAt == null && dates.Contains(d.ExpiresOn))
                .Select(d => d.TenantId)
                .Distinct()
                .ToListAsync(cancellationToken);
        }

        // Un fallo en una empresa no deja sin aviso a las demás; al final se relanza para que Hangfire reintente.
        var failed = new List<Guid>();
        foreach (var tenantId in tenants)
        {
            try
            {
                await PublishForTenantAsync(tenantId, today, dates, cancellationToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogError(e, "Falló el aviso de caducidades del {Date} de la empresa {TenantId}", today, tenantId);
                failed.Add(tenantId);
            }
        }

        if (failed.Count > 0)
        {
            throw new InvalidOperationException($"Falló el aviso de caducidades de {failed.Count} empresa(s): {string.Join(", ", failed)}.");
        }
    }

    private async Task PublishForTenantAsync(Guid tenantId, DateOnly today, DateOnly[] dates, CancellationToken ct)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FleetDbContext>();
        db.UseTenant(tenantId);

        // Con el filtro de la empresa activo: los documentos de vehículos dados de baja no avisan.
        var rows = await (
                from d in db.ComplianceDocuments.AsNoTracking()
                join v in db.Vehicles on d.VehicleId equals v.Id into vehicles
                from v in vehicles.DefaultIfEmpty()
                where dates.Contains(d.ExpiresOn) && (d.VehicleId == null || v != null)
                orderby d.ExpiresOn, d.Type
                select new { Document = d, Plate = v == null ? null : v.Plate })
            .ToListAsync(ct);
        if (rows.Count == 0)
        {
            return;
        }

        var documents = rows
            .Select(r => new ExpiringComplianceDocument(
                r.Document.Id,
                r.Document.Type,
                r.Plate,
                r.Document.DriverUserId,
                r.Document.Reference,
                r.Document.ExpiresOn,
                ComplianceRules.DaysLeft(r.Document.ExpiresOn, today)))
            .ToList();

        // Id determinista por empresa y día: si Hangfire repite el job, el Outbox rechaza el duplicado y no hay dos correos.
        var integrationEvent = new ComplianceDocumentsExpiringIntegrationEvent(
            EventIdFor(tenantId, today), timeProvider.GetUtcNow(), tenantId, today, documents);
        db.OutboxMessages.Add(OutboxMessage.From(integrationEvent));
        try
        {
            await db.SaveChangesAsync(ct);
            logger.LogInformation("Aviso de caducidades del {Date} de la empresa {TenantId}: {Count} documento(s)", today, tenantId, documents.Count);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            logger.LogInformation("El aviso de caducidades del {Date} de la empresa {TenantId} ya estaba publicado", today, tenantId);
        }
    }

    internal static Guid EventIdFor(Guid tenantId, DateOnly date)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"fleet:compliance-reminders:{tenantId:N}:{date:yyyy-MM-dd}"));
        return new Guid(hash.AsSpan(0, 16));
    }
}
