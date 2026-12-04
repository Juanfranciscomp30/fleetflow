using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace FleetFlow.Modules.Fleet.IntegrationTests;

/// <summary>
/// Levanta la API completa contra un PostgreSQL real en Docker (Testcontainers).
/// La autenticación se sustituye por <see cref="TestAuthHandler"/>: el usuario se elige con cabeceras,
/// así estos tests no dependen de cómo emita los JWT el módulo Tenants. Los correos van a un SMTP falso en memoria
/// (<see cref="FakeSmtpServer"/>) y el reloj es <see cref="FixedTimeProvider"/> (por defecto, 15/12/2026 a las 11:00 en Madrid).
/// </summary>
public sealed class FleetApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public static readonly DateTimeOffset DefaultNow = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);

    /// <summary>Fecha de hoy en Madrid según <see cref="DefaultNow"/>.</summary>
    public static readonly DateOnly Today = new(2026, 12, 15);

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public FakeSmtpServer Smtp { get; } = new();

    public FixedTimeProvider Clock { get; } = new(DefaultNow);

    public async Task InitializeAsync() => await _postgres.StartAsync();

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
        // Redis no se usa en estos tests; abortConnect=false evita que falle el arranque.
        builder.UseSetting("ConnectionStrings:redis", "localhost:6379,abortConnect=false");
        // La API exige clave JWT al arrancar desde que se fusionó Tenants (aquí solo la usa Testing:RealAuth).
        builder.UseSetting("Jwt:SigningKey", "clave-de-test-con-al-menos-32-bytes-ok");
        builder.UseSetting("Smtp:Host", "127.0.0.1");
        builder.UseSetting("Smtp:Port", Smtp.Port.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Smtp:From", "avisos@fleetflow.test");
        builder.UseSetting("Outbox:PollingIntervalMilliseconds", "500");

        builder.ConfigureServices((context, services) =>
        {
            services.AddSingleton<TimeProvider>(Clock);

            // Con Testing:RealAuth=true se prueba la autenticación que trae la API, sin sustituirla.
            if (context.Configuration["Testing:RealAuth"] == "true")
            {
                return;
            }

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

    /// <summary>Cliente HTTP autenticado como un usuario de <paramref name="tenantId"/> con el rol dado (y, si se indica, ese <c>sub</c>).</summary>
    public HttpClient CreateClientFor(Guid? tenantId, string role = TestRoles.Office, Guid? userId = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        if (userId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId.Value.ToString());
        }

        if (tenantId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenantId.Value.ToString());
        }

        return client;
    }

    public HttpClient CreateAnonymousClient() => CreateClient();

    /// <summary>Cliente contra la API con su autenticación real (sin <see cref="TestAuthHandler"/>).</summary>
    public HttpClient CreateClientWithRealAuth() =>
        WithWebHostBuilder(builder => builder.UseSetting("Testing:RealAuth", "true")).CreateClient();
}

[CollectionDefinition(Name)]
public sealed class FleetApiCollection : ICollectionFixture<FleetApiFactory>
{
    public const string Name = "Fleet API";
}
