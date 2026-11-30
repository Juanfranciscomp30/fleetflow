using Hangfire;
using Hangfire.PostgreSql;

namespace FleetFlow.Api;

/// <summary>Hangfire compartido por todos los módulos, con almacenamiento en el mismo PostgreSQL (esquema <c>hangfire</c>).</summary>
internal static class BackgroundJobs
{
    public static IServiceCollection AddFleetFlowBackgroundJobs(this IServiceCollection services)
    {
        services.AddHangfire((sp, config) => config
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UsePostgreSqlStorage(
                options => options.UseNpgsqlConnection(sp.GetRequiredService<IConfiguration>().GetConnectionString("fleetflowdb")),
                new PostgreSqlStorageOptions { QueuePollInterval = TimeSpan.FromSeconds(2), PrepareSchemaIfNecessary = true }));

        services.AddHangfireServer(options => options.WorkerCount = 2);
        return services;
    }

    /// <summary>Panel de Hangfire en /hangfire: solo en Development (por defecto solo admite peticiones locales).</summary>
    public static WebApplication MapFleetFlowJobsDashboard(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.MapHangfireDashboard("/hangfire");
        }

        return app;
    }
}
