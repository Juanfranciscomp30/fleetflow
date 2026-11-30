using FleetFlow.Modules.Incidents.Api;
using FleetFlow.Modules.Incidents.Application;
using FleetFlow.Modules.Incidents.Infrastructure;
using FleetFlow.Modules.Incidents.Infrastructure.Outbox;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.SharedKernel.Modules;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace FleetFlow.Modules.Incidents;

/// <summary>Punto de entrada del módulo Incidents (spec 005): registra sus servicios y expone sus endpoints.</summary>
public sealed class IncidentsModule : IModule
{
    /// <summary>Admin, Office o Driver, siempre con empresa: ver y reportar.</summary>
    public const string ReportPolicy = "incidents:report";

    /// <summary>Admin u Office, siempre con empresa: cambiar de estado.</summary>
    public const string ManagePolicy = "incidents:manage";

    internal const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public string Name => "incidents";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<ITenantContext, HttpTenantContext>();
        services.TryAddSingleton(TimeProvider.System);

        // Reutiliza el NpgsqlDataSource que registra el host (Aspire): una sola configuración de conexión.
        services.AddDbContext<IncidentsDbContext>((sp, options) =>
            options.UseNpgsql(
                sp.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, IncidentsDbContext.Schema)));

        // Primero las migraciones (IHostedService.StartAsync) y después el procesador del Outbox.
        services.AddHostedService<IncidentsMigrationsHostedService>();
        services.AddHostedService<OutboxProcessor>();

        services.AddScoped<CurrentUser>();
        services.AddScoped<IncidentService>();

        services.AddAuthorizationBuilder()
            .AddPolicy(ReportPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(IncidentsRoles.Admin, IncidentsRoles.Office, IncidentsRoles.Driver)
                .RequireAssertion(context => HttpTenantContext.TryGetTenantId(context.User, out _)))
            .AddPolicy(ManagePolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(IncidentsRoles.Admin, IncidentsRoles.Office)
                .RequireAssertion(context => HttpTenantContext.TryGetTenantId(context.User, out _)));

        // Sin un esquema por defecto, un 401/403 se convierte en 500. Si el host aún no tiene JWT, se usa uno que no autentica a nadie.
        services.AddAuthentication();
        services.AddOptions<AuthenticationOptions>().PostConfigure(options =>
        {
            if (options.DefaultScheme is null && options.DefaultAuthenticateScheme is null && options.DefaultChallengeScheme is null)
            {
                options.AddScheme<NoAuthenticationHandler>(NoAuthenticationHandler.SchemeName, displayName: null);
                options.DefaultScheme = NoAuthenticationHandler.SchemeName;
            }
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/incidents").WithTags("Incidents");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
        group.MapIncidentEndpoints();
    }
}
