using FleetFlow.Modules.Incidents.Api;
using FleetFlow.Modules.Incidents.Application;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Infrastructure;
using FleetFlow.Modules.Incidents.Infrastructure.Outbox;
using FleetFlow.Modules.Incidents.Infrastructure.Persistence;
using FleetFlow.Modules.Incidents.Integration;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.SharedKernel.Messaging;
using FleetFlow.SharedKernel.Modules;
using FleetFlow.SharedKernel.MultiTenancy;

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
        services.AddScoped<FamilyNoticeService>();
        services.AddScoped<IIncidentStatusDirectory, IncidentStatusDirectory>();

        // Spec 023: revisión de salida con fallos (Outbox de Routes) → incidencia de avería.
        services.AddScoped<IIntegrationEventHandler<TripInspectionFailedIntegrationEvent>, TripInspectionFailedHandler>();

        services.AddAuthorizationBuilder()
            .AddPolicy(ReportPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Admin, Roles.Office, Roles.Driver)
                .RequireTenant())
            .AddPolicy(ManagePolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Admin, Roles.Office)
                .RequireTenant());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/incidents").WithTags("Incidents");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
        group.MapIncidentEndpoints();
    }
}