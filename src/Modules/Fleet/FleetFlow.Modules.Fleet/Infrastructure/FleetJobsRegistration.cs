using FleetFlow.Modules.Fleet.Application;

using Hangfire;

using Microsoft.Extensions.Hosting;

namespace FleetFlow.Modules.Fleet.Infrastructure;

/// <summary>Registra (o actualiza) al arrancar el job diario de avisos de caducidad en Hangfire (spec 022).</summary>
internal sealed class FleetJobsRegistration(IRecurringJobManager recurringJobs) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken)
    {
        recurringJobs.AddOrUpdate<ComplianceReminderJob>(
            ComplianceReminderJob.RecurringJobId,
            job => job.RunAsync(CancellationToken.None),
            ComplianceReminderJob.Cron,
            new RecurringJobOptions { TimeZone = FleetClock.TimeZone });
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
