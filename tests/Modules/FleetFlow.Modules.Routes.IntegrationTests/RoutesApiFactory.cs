using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>
/// Levanta la API completa contra un PostgreSQL real en Docker (Testcontainers).
/// La autenticación se sustituye por <see cref="TestAuthHandler"/>: el usuario se elige con cabeceras,
/// con los mismos claims que emite Tenants en el JWT (sub, role, tenant_id).
/// </summary>
public sealed class RoutesApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public async Task InitializeAsync() => await _postgres.StartAsync();

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:fleetflowdb", _postgres.GetConnectionString());
        // Tenants valida al arrancar que exista la clave del JWT (estos tests usan TestAuthHandler).
        builder.UseSetting("Jwt:SigningKey", "clave-de-test-con-al-menos-32-bytes-ok");
        // Redis no se usa en estos tests; abortConnect=false evita que falle el arranque.
        builder.UseSetting("ConnectionStrings:redis", "localhost:6379,abortConnect=false");

        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication(options =>
                {
                    options.DefaultScheme = TestAuthHandler.SchemeName;
                    options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                    options.DefaultForbidScheme = TestAuthHandler.SchemeName;
                })
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }

    /// <summary>Cliente HTTP autenticado como un usuario de <paramref name="tenantId"/> con el rol dado.</summary>
    public HttpClient CreateClientFor(Guid? tenantId, string role = TestRoles.Office, Guid? userId = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, (userId ?? Guid.NewGuid()).ToString());
        if (tenantId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenantId.Value.ToString());
        }

        return client;
    }

    public HttpClient CreateAnonymousClient() => CreateClient();
}

[CollectionDefinition(Name)]
public sealed class RoutesApiCollection : ICollectionFixture<RoutesApiFactory>
{
    public const string Name = "Routes API";
}
