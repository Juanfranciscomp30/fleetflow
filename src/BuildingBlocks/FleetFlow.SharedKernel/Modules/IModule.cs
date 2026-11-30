using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.SharedKernel.Modules;

/// <summary>Contrato que implementa cada módulo para engancharse al host (FleetFlow.Api).</summary>
public interface IModule
{
    /// <summary>Nombre corto del módulo; se usa como prefijo de ruta y esquema de base de datos.</summary>
    string Name { get; }

    void Register(IServiceCollection services, IConfiguration configuration);

    void MapEndpoints(IEndpointRouteBuilder endpoints);

    /// <summary>Tareas de arranque (p. ej. aplicar migraciones en Development y Testing). Opcional.</summary>
    Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken) => Task.CompletedTask;
}
