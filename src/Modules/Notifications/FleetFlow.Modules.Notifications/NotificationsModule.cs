using FleetFlow.SharedKernel.Modules;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Notifications;

/// <summary>Punto de entrada del módulo Notifications: registra sus servicios y expone sus endpoints.</summary>
public sealed class NotificationsModule : IModule
{
    public string Name => "notifications";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/notifications").WithTags("Notifications");
        group.MapGet("/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }));
    }
}
