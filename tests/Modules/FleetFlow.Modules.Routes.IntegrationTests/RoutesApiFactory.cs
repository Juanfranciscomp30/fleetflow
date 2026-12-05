using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>
/// Levanta la API completa contra un PostgreSQL real en Docker (Testcontainers).
/// La autenticación se sustituye por <see cref="TestAuthHandler"/>: el usuario se elige con cabeceras,
/// con los mismos claims que emite Tenants en el JWT (sub, role, tenant_id).
/// </summary>
public sealed class RoutesApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:7-alpine").Build();

    /// <summary>SMTP falso en memoria: correos a las familias (spec 021).</summary>
    public FakeSmtpServer Smtp { get; } = new();

    public const string PublicBaseUrl = "https://fleetflow.test";

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync() => await Task.WhenAll(_postgres.StartAsync(), _redis.StartAsync());

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await _redis.DisposeAsync();
        await Smtp.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:fleetflowdb", _postgres.GetConnectionString());
        // Tenants valida al arrancar que exista la clave del JWT (estos tests usan TestAuthHandler).
        builder.UseSetting("Jwt:SigningKey", "clave-de-test-con-al-menos-32-bytes-ok");
        // Redis real: es el backplane de SignalR (spec 007).
        builder.UseSetting("ConnectionStrings:redis", _redis.GetConnectionString());
        // El simulador GPS no corre solo: los tests lanzan cada paso a mano (spec 007).
        builder.UseSetting("Routes:Simulation:Enabled", "false");
        builder.UseSetting("Smtp:Host", "127.0.0.1");
        builder.UseSetting("Smtp:Port", Smtp.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Smtp:From", "avisos@fleetflow.test");
        builder.UseSetting("Outbox:PollingIntervalMilliseconds", "300");
        // Spec 025: el Outbox propio de Incidents y la URL pública de los enlaces que van en los correos.
        builder.UseSetting("Incidents:Outbox:PollIntervalMilliseconds", "300");
        builder.UseSetting("Notifications:PublicBaseUrl", PublicBaseUrl);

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
