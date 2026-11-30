using FleetFlow.Modules.Billing.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>
/// Job recurrente de Hangfire (spec 004, CA-13): el día 1 a las 06:00 (Madrid) factura el mes anterior
/// de todas las empresas con perfil de facturación. Cada empresa se procesa en su propio scope y transacción.
/// </summary>
internal sealed class MonthlyInvoicingJob(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<MonthlyInvoicingJob> logger)
{
    public const string RecurringJobId = "billing:monthly-invoices";
    public const string Cron = "0 6 1 * *";

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var previousMonth = BillingClock.LocalNow(timeProvider).AddMonths(-1);
        var (year, month) = (previousMonth.Year, previousMonth.Month);

        List<Guid> tenants;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            // Único sitio que lee todas las empresas a la vez: solo sus identificadores.
            tenants = await scope.ServiceProvider.GetRequiredService<BillingDbContext>().Profiles
                .IgnoreQueryFilters()
                .Select(p => p.TenantId)
                .ToListAsync(cancellationToken);
        }

        foreach (var tenantId in tenants)
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<BillingDbContext>().UseTenant(tenantId);

            var result = await scope.ServiceProvider.GetRequiredService<InvoiceGenerator>().GenerateAsync(year, month, cancellationToken);
            logger.LogInformation(
                "Facturación {Month}/{Year} de la empresa {TenantId}: {Created} creadas, {Skipped} omitidas",
                month, year, tenantId, result.Value?.Created, result.Value?.Skipped);
        }
    }
}
