using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace FleetFlow.Api.Tests;

/// <summary>
/// API completa contra un PostgreSQL real, con un wwwroot temporal que imita el build de Angular.
/// </summary>
public sealed class FrontendApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string IndexMarker = "<app-root>FleetFlow SPA de prueba</app-root>";

    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();
    private readonly string _webRoot = Path.Combine(Path.GetTempPath(), $"fleetflow-wwwroot-{Guid.NewGuid():N}");

    public async Task InitializeAsync()
    {
        Directory.CreateDirectory(_webRoot);
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "index.html"), $"<!doctype html><html><body>{IndexMarker}</body></html>");
        // Ficheros de la PWA (spec 020) y un bundle con hash, como los genera el build de producción.
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "manifest.webmanifest"), """{"name":"FleetFlow"}""");
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "ngsw.json"), "{}");
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "ngsw-worker.js"), "// service worker");
        await File.WriteAllTextAsync(Path.Combine(_webRoot, "main-ABC123.js"), "// bundle");
        await _postgres.StartAsync();
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _postgres.DisposeAsync();
        Directory.Delete(_webRoot, recursive: true);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseWebRoot(_webRoot);
        builder.UseSetting("ConnectionStrings:fleetflowdb", _postgres.GetConnectionString());
        builder.UseSetting("ConnectionStrings:redis", "localhost:6379,abortConnect=false");
        builder.UseSetting("Jwt:SigningKey", "clave-de-test-con-al-menos-32-bytes-ok");
    }
}
