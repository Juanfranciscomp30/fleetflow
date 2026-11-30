using FleetFlow.SharedKernel.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Fleet;

/// <summary>Punto de entrada del módulo Fleet: registra sus servicios y expone sus endpoints.</summary>
public sealed class FleetModule : IModule
{
    public string Name => "fleet";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/fleet").WithTags("Fleet");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
    }
}
