using FleetFlow.Modules.Billing.Application;

using Hangfire;

using Microsoft.Extensions.Hosting;

namespace FleetFlow.Modules.Billing.Infrastructure;

/// <summary>Registra (o actualiza) al arrancar el job recurrente de facturación mensual en Hangfire.</summary>
internal sealed class BillingJobsRegistration(IRecurringJobManager recurringJobs) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        recurringJobs.AddOrUpdate<MonthlyInvoicingJob>(
            MonthlyInvoicingJob.RecurringJobId,
            job => job.RunAsync(CancellationToken.None),
            MonthlyInvoicingJob.Cron,
            new RecurringJobOptions { TimeZone = BillingClock.TimeZone });
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
