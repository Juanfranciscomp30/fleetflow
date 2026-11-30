using FleetFlow.SharedKernel.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Incidents;

/// <summary>Punto de entrada del módulo Incidents (spec 005): registra sus servicios y expone sus endpoints.</summary>
public sealed class IncidentsModule : IModule
{
    public string Name => "incidents";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/incidents").WithTags("Incidents");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
    }
}
