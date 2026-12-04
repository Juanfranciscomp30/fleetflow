using FleetFlow.Modules.Tenants.Application;
using FleetFlow.Modules.Tenants.Auth;
using FleetFlow.Modules.Tenants.Contracts;
using FleetFlow.Modules.Tenants.Domain;
using FleetFlow.Modules.Tenants.Endpoints;
using FleetFlow.Modules.Tenants.Infrastructure;
using FleetFlow.SharedKernel.Modules;
using FleetFlow.SharedKernel.MultiTenancy;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace FleetFlow.Modules.Tenants;

/// <summary>Punto de entrada del módulo Tenants: empresas, usuarios, Identity y autenticación JWT.</summary>
public sealed class TenantsModule : IModule
{
    public string Name => "tenants";

    public void Register(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(TimeProvider.System);

        services.AddDbContext<TenantsDbContext>((sp, options) => options
            .UseNpgsql(sp.GetRequiredService<NpgsqlDataSource>(),
                npgsql => npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TenantsDbContext.Schema))
            .AddInterceptors(sp.GetRequiredService<TenantSaveChangesInterceptor>()));

        services.AddIdentityCore<User>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireDigit = true;
                options.Password.RequireNonAlphanumeric = false;
                // La unicidad del email es global y la garantiza un índice único: la comprobación de Identity
                // pasaría por el filtro de empresa y no vería a las demás.
                options.User.RequireUniqueEmail = false;
                // El nombre de usuario es el email, ya validado: se admiten ñ, tildes, apóstrofos...
                options.User.AllowedUserNameCharacters = string.Empty;
            })
            .AddEntityFrameworkStores<TenantsDbContext>();

        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddSingleton<JwtTokenIssuer>();
        services.AddScoped<ITenantDirectory, TenantDirectory>();
        services.AddScoped<ITenantUserDirectory, TenantUserDirectory>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwtOptions) =>
            {
                var jwt = jwtOptions.Value;
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Issuer,
                    ValidAudience = jwt.Audience,
                    IssuerSigningKey = JwtTokenIssuer.CreateKey(jwt.SigningKey),
                    ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
                    NameClaimType = FleetFlowClaims.UserId,
                    RoleClaimType = FleetFlowClaims.Role,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });
        services.AddAuthorization();
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/tenants/ping", () => TypedResults.Ok(new { module = Name, status = "ok" }))
            .WithTags("Tenants")
            .AllowAnonymous();
        endpoints.MapTenantEndpoints();
        endpoints.MapAuthEndpoints();
        endpoints.MapUserEndpoints();
    }

    public async Task InitializeAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        // Migraciones al arrancar en Development y Testing, y en producción si Database:MigrateOnStartup=true (Render, spec 010).
        var environment = services.GetRequiredService<IHostEnvironment>();
        var migrateOnStartup = services.GetRequiredService<IConfiguration>().GetValue<bool>("Database:MigrateOnStartup");
        if (environment.IsDevelopment() || environment.IsEnvironment("Testing") || migrateOnStartup)
        {
            await services.GetRequiredService<TenantsDbContext>().Database.MigrateAsync(cancellationToken);
        }
    }
}
