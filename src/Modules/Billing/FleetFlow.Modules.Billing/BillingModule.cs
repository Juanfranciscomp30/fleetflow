using FleetFlow.SharedKernel.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Billing;

/// <summary>Punto de entrada del módulo Billing: registra sus servicios y expone sus endpoints.</summary>
public sealed class BillingModule : IModule
{
    public string Name => "billing";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/billing").WithTags("Billing");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
    }
}
