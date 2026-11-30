using FleetFlow.Modules.Fleet.Api;
using FleetFlow.Modules.Fleet.Application;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Fleet.Infrastructure;
using FleetFlow.Modules.Fleet.Infrastructure.Persistence;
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

namespace FleetFlow.Modules.Fleet;

/// <summary>Punto de entrada del módulo Fleet: registra sus servicios y expone sus endpoints.</summary>
public sealed class FleetModule : IModule
{
    /// <summary>Admin u Office, siempre con empresa (claim tenant_id con un Guid válido).</summary>
    public const string ManageFleetPolicy = "fleet:manage";

    internal const string MigrationsHistoryTable = "__EFMigrationsHistory";

    public string Name => "fleet";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.TryAddScoped<ITenantContext, HttpTenantContext>();
        services.TryAddSingleton(TimeProvider.System);

        // Reutiliza el NpgsqlDataSource que registra el host (Aspire): una sola configuración de conexión.
        services.AddDbContext<FleetDbContext>((sp, options) =>
            options.UseNpgsql(
                sp.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsHistoryTable(MigrationsHistoryTable, FleetDbContext.Schema)));

        services.AddHostedService<FleetMigrationsHostedService>();
        services.AddScoped<VehicleService>();
        services.AddScoped<IVehicleDirectory, VehicleDirectory>();

        services.AddAuthorizationBuilder()
            .AddPolicy(ManageFleetPolicy, policy => policy
                .RequireAuthenticatedUser()
                .RequireRole(FleetRoles.Admin, FleetRoles.Office)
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
        var group = endpoints.MapGroup("/api/fleet").WithTags("Fleet");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
        group.MapVehicleEndpoints();
    }
}
