using FleetFlow.Modules.Billing;
using FleetFlow.Modules.Fleet;
using FleetFlow.Modules.Incidents;
using FleetFlow.Modules.Notifications;
using FleetFlow.Modules.Routes;
using FleetFlow.Modules.Tenants;
using FleetFlow.SharedKernel.Modules;

namespace FleetFlow.Api;

/// <summary>Composición explícita de los módulos (sin escaneo por reflexión: se ve de un vistazo qué hay cargado).</summary>
internal static class ModuleRegistration
{
    private static readonly IModule[] Modules =
    [
        new TenantsModule(),
        new FleetModule(),
        new RoutesModule(),
        new IncidentsModule(),
        new BillingModule(),
        new NotificationsModule(),
    ];

    public static IServiceCollection AddFleetFlowModules(this IServiceCollection services, IConfiguration configuration)
    {
        foreach (var module in Modules)
        {
            module.Register(services, configuration);
        }

        return services;
    }

    public static WebApplication MapFleetFlowModules(this WebApplication app)
    {
        foreach (var module in Modules)
        {
            module.MapEndpoints(app);
        }

        return app;
    }

    public static async Task InitializeFleetFlowModulesAsync(this WebApplication app, CancellationToken cancellationToken = default)
    {
        await using var scope = app.Services.CreateAsyncScope();
        foreach (var module in Modules)
        {
            await module.InitializeAsync(scope.ServiceProvider, cancellationToken);
        }
    }
}
