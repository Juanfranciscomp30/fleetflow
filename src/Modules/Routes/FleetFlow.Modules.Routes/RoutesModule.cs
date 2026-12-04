using System.Threading.RateLimiting;

using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Api;
using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Application.FamilyNotices;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Infrastructure;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
using FleetFlow.Modules.Routes.Infrastructure.Tracking;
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

    /// <summary>Límite de la página pública de seguimiento: 30 peticiones por minuto y por IP (spec 021).</summary>
    public const string PublicTrackingRateLimit = "routes:public-tracking";

    internal const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public string Name => "routes";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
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
        services.AddScoped<DevicePositionService>();
        services.AddScoped<CurrentUser>();
        services.AddScoped<FamilyTrackingService>();

        // Spec 025: avisos de retraso a las familias (contactos para Incidents y Notifications, banner del enlace).
        services.AddSingleton<TrackingTokens>();
        services.AddScoped<IFamilyContactDirectory, FamilyContactDirectory>();
        services.AddScoped<IIntegrationEventHandler<FamilyNoticeRequestedIntegrationEvent>, FamilyNoticeRequestedHandler>();
        services.AddScoped<IIntegrationEventHandler<IncidentStatusChangedIntegrationEvent>, IncidentStatusChangedHandler>();

        // Outbox de Routes (spec 021): después de las migraciones (los hosted services arrancan en orden).
        services.AddHostedService<OutboxProcessor<RoutesDbContext>>();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // 30 peticiones/min por IP y enlace (CA-10): quien sondea su enlace cada 15 s va sobrado.
            options.AddPolicy(PublicTrackingRateLimit, context => RateLimitPartition.GetFixedWindowLimiter(
                $"{ClientIp(context)}|{context.Request.RouteValues["token"]}",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            // Y un tope por IP para toda la página pública: frena a quien prueba tokens, pero deja sitio
            // a muchas familias detrás de la misma IP (wifi del colegio, CGNAT del operador).
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
                context.Request.Path.StartsWithSegments("/api/public/tracking")
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        ClientIp(context),
                        _ => new FixedWindowRateLimiterOptions { PermitLimit = 300, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 })
                    : RateLimitPartition.GetNoLimiter(string.Empty));
        });

        // GPS simulado + tiempo real (spec 007). El backplane de Redis lo configura el host.
        services.AddSignalR();
        services.AddHubAccessToken();
        services.AddOptions<RouteSimulationOptions>().Bind(configuration.GetSection(RouteSimulationOptions.Section));
        services.AddScoped<TripTrackingService>();
        services.AddSingleton<ITripPositionPublisher, SignalRTripPositionPublisher>();
        if (configuration.GetValue<bool?>(RouteSimulationOptions.Section + ":Enabled") != false)
        {
            services.AddHostedService<TripSimulationHostedService>();
        }

        services.AddAuthorizationBuilder()
            .AddPolicy(ManageRoutesPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Admin, Roles.Office)
                .RequireTenant())
            .AddPolicy(OperateTripsPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Admin, Roles.Office, Roles.Driver)
                .RequireTenant())
            .AddPolicy(DriveRoutesPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(Roles.Driver)
                .RequireTenant());
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/routes").WithTags("Routes");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
        group.MapRouteEndpoints();
        group.MapPassengerEndpoints();
        group.MapTripEndpoints();
        endpoints.MapPublicTrackingEndpoints();

        // Al caducar el JWT se cierra la conexión: un usuario dado de baja no sigue viendo el mapa con la pestaña abierta.
        endpoints.MapHub<TrackingHub>(TrackingHubContract.Path, options => options.CloseOnAuthenticationExpiration = true)
            .RequireAuthorization(ManageRoutesPolicy);
    }

    private static string ClientIp(HttpContext context) => context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}