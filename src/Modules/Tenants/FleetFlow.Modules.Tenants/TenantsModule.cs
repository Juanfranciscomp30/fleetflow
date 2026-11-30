using FleetFlow.SharedKernel.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Tenants;

/// <summary>Punto de entrada del módulo Tenants: registra sus servicios y expone sus endpoints.</summary>
public sealed class TenantsModule : IModule
{
    public string Name => "tenants";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/tenants").WithTags("Tenants");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
    }
}
