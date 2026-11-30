using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.SharedKernel.MultiTenancy;

public static class MultiTenancyServiceCollectionExtensions
{
    /// <summary>Registra el contexto de empresa (desde el JWT) y el interceptor de escritura para los DbContext.</summary>
    public static IServiceCollection AddTenantContext(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<TenantContext>();
        services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<TenantContext>());
        services.AddScoped<TenantSaveChangesInterceptor>();
        return services;
    }
}
