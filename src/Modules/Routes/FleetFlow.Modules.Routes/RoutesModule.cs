using FleetFlow.Modules.Routes.Api;
using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Infrastructure;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.Modules.Routes.Infrastructure.Tracking;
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

namespace FleetFlow.Modules.Routes;

/// <summary>Punto de entrada del módulo Routes: registra sus servicios y expone sus endpoints.</summary>
public sealed class RoutesModule : IModule
{
    /// <summary>Admin y Office, siempre con empresa (claim tenant_id con un Guid válido).</summary>
    public const string ManageRoutesPolicy = "routes:manage";

    /// <summary>Admin, Office y Driver con empresa: operar viajes (el servicio limita al conductor a lo suyo).</summary>
    public const string OperateTripsPolicy = "routes:operate";

    /// <summary>Driver con empresa: sus rutas asignadas.</summary>
    public const string DriveRoutesPolicy = "routes:drive";

    internal const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public string Name => "routes";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<ITenantContext, HttpTenantContext>();
        services.TryAddSingleton(TimeProvider.System);

        // Reutiliza el NpgsqlDataSource que registra el host (Aspire): una sola configuración de conexión.
        services.AddDbContext<RoutesDbContext>((sp, options) =>
            options.UseNpgsql(
                sp.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, RoutesDbContext.Schema)));

        services.AddHostedService<RoutesMigrationsHostedService>();
        services.AddScoped<RouteService>();
        services.AddScoped<PassengerService>();
        services.AddScoped<TripService>();
        services.AddScoped<CurrentUser>();

        // GPS simulado + tiempo real (spec 005). El backplane de Redis lo configura el host.
        services.AddSignalR();
        services.AddOptions<RouteSimulationOptions>().Bind(configuration.GetSection(RouteSimulationOptions.Section));
        services.AddScoped<TripTrackingService>();
        services.AddSingleton<ITripPositionPublisher, SignalRTripPositionPublisher>();
        if (configuration.GetValue(RouteSimulationOptions.Section + ":Enabled", defaultValue: true))
        {
            services.AddHostedService<TripSimulationHostedService>();
        }

        services.AddAuthorizationBuilder()
            .AddPolicy(ManageRoutesPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(RoutesRoles.Admin, RoutesRoles.Office)
                .RequireAssertion(context => HttpTenantContext.TryGetTenantId(context.User, out _)))
            .AddPolicy(OperateTripsPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(RoutesRoles.Admin, RoutesRoles.Office, RoutesRoles.Driver)
                .RequireAssertion(context => HttpTenantContext.TryGetTenantId(context.User, out _)))
            .AddPolicy(DriveRoutesPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(RoutesRoles.Driver)
                .RequireAssertion(context => HttpTenantContext.TryGetTenantId(context.User, out _)));

        // Sin un esquema por defecto, un 401/403 se convierte en 500. Si el host aún no tiene JWT, se usa uno que no autentica a nadie.
        services.AddAuthentication();
        services.AddOptions<AuthenticationOptions>().PostConfigure(options =>
        {
            // Solo si no hay NINGÚN esquema: si Tenants registra su JWT sin marcarlo por defecto, no se pisa.
            if (options.DefaultScheme is null && options.DefaultAuthenticateScheme is null && options.DefaultChallengeScheme is null
                && !options.Schemes.Any())
            {
                options.AddScheme<NoAuthenticationHandler>(NoAuthenticationHandler.SchemeName, displayName: null);
                options.DefaultScheme = NoAuthenticationHandler.SchemeName;
            }
        });
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/routes").WithTags("Routes");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
        group.MapRouteEndpoints();
        group.MapPassengerEndpoints();
        group.MapTripEndpoints();

        endpoints.MapHub<TrackingHub>(TrackingHubContract.Path).RequireAuthorization(ManageRoutesPolicy);
    }
}
