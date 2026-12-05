using FleetFlow.Modules.Fleet.Api;
using FleetFlow.Modules.Fleet.Application;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Fleet.Infrastructure;
using FleetFlow.Modules.Fleet.Infrastructure.Persistence;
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

namespace FleetFlow.Modules.Fleet;

/// <summary>Punto de entrada del módulo Fleet: registra sus servicios y expone sus endpoints.</summary>
public sealed class FleetModule : IModule
{
    /// <summary>Admin u Office, siempre con empresa (claim tenant_id con un Guid válido).</summary>
    public const string ManageFleetPolicy = "fleet:manage";

    /// <summary>Conductor con empresa: solo sus propios documentos (spec 022).</summary>
    public const string DriverPolicy = "fleet:driver";

    internal const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public string Name => "fleet";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        // Reutiliza el NpgsqlDataSource que registra el host (Aspire): una sola configuración de conexión.
        services.AddDbContext<FleetDbContext>((sp, options) =>
            options.UseNpgsql(
                sp.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, FleetDbContext.Schema)));

        // Orden importante: primero las migraciones, luego el job y el procesador del Outbox.
        services.AddHostedService<FleetMigrationsHostedService>();
        services.AddHostedService<FleetJobsRegistration>();
        services.AddHostedService<OutboxProcessor<FleetDbContext>>();

        services.AddScoped<VehicleService>();
        services.AddScoped<IVehicleDirectory, VehicleDirectory>();
        services.AddScoped<ComplianceDocumentService>();
        services.AddTransient<ComplianceReminderJob>();

        services.AddAuthorizationBuilder()
            .AddPolicy(ManageFleetPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Admin, Roles.Office)
                .RequireTenant())
            .AddPolicy(DriverPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Driver)
                .RequireTenant());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/fleet").WithTags("Fleet");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
        group.MapVehicleEndpoints();
        group.MapComplianceDocumentEndpoints();
    }
}
