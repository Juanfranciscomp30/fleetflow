using FleetFlow.Modules.Routes.Api;
using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Infrastructure;
using FleetFlow.Modules.Routes.Infrastructure.Persistence;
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

        services.AddAuthorizationBuilder()
            .AddPolicy(ManageRoutesPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(RoutesRoles.Admin, RoutesRoles.Office)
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
    }
}
