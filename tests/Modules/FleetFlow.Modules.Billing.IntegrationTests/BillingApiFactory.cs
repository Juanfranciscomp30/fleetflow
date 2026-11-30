using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace FleetFlow.Modules.Billing.IntegrationTests;

/// <summary>
/// API completa contra PostgreSQL real en Docker y un servidor SMTP falso en memoria (<see cref="FakeSmtpServer"/>). La autenticación se sustituye por <see cref="TestAuthHandler"/>
/// y el reloj por <see cref="FixedTimeProvider"/> (por defecto, 15/12/2026: noviembre ya está cerrado).
/// </summary>
public sealed class BillingApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset DefaultNow = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public FakeSmtpServer Smtp { get; } = new();

    public FixedTimeProvider Clock { get; } = new(DefaultNow);

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        await Smtp.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:fleetflowdb", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:redis", "localhost:6379,abortConnect=false");
        // La API exige clave JWT al arrancar desde que se fusionó Tenants.
        builder.UseSetting("Jwt:SigningKey", "clave-de-test-con-al-menos-32-bytes-ok");
        builder.UseSetting("Smtp:Host", "127.0.0.1");
        builder.UseSetting("Smtp:Port", Smtp.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Smtp:From", "facturacion@fleetflow.test");
        builder.UseSetting("Outbox:PollingIntervalMilliseconds", "500");

        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);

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
    public HttpClient CreateClientFor(Guid? tenantId, string role = TestRoles.Office)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        if (tenantId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenantId.Value.ToString());
        }

        return client;
    }

    public HttpClient CreateAnonymousClient() => CreateClient();
}

[CollectionDefinition(Name)]
public sealed class BillingApiCollection : ICollectionFixture<BillingApiFactory>
{
    public const string Name = "Billing API";
}
