using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace FleetFlow.IntegrationTests.Infrastructure;

/// <summary>Levanta la API completa contra un PostgreSQL real y vacío en un contenedor.</summary>
public sealed class FleetFlowApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SigningKey = "clave-de-test-con-al-menos-32-bytes-ok";
    public const string Issuer = "fleetflow";
    public const string Audience = "fleetflow";

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17-alpine").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:fleetflowdb", _db.GetConnectionString());
        builder.UseSetting("ConnectionStrings:redis", "localhost:6379,abortConnect=false");
        builder.UseSetting("Jwt:SigningKey", SigningKey);
        builder.UseSetting("Jwt:Issuer", Issuer);
        builder.UseSetting("Jwt:Audience", Audience);
    }

    public Task InitializeAsync() => _db.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }
}
