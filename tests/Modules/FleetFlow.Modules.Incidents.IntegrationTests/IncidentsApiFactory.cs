using System.Collections.Concurrent;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.SharedKernel.Messaging;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace FleetFlow.Modules.Incidents.IntegrationTests;

/// <summary>
/// API completa contra un PostgreSQL real en Docker (Testcontainers), con autenticación por cabeceras (<see cref="TestAuthHandler"/>)
/// y un consumidor de eventos de prueba (<see cref="ReceivedEvents"/>) para comprobar el Outbox.
/// </summary>
public sealed class IncidentsApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    /// <summary>Eventos de integración recibidos por el consumidor de prueba.</summary>
    public ConcurrentQueue<IIntegrationEvent> ReceivedEvents { get; } = new();

    public string ConnectionString => _postgres.GetConnectionString();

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
        builder.UseSetting("ConnectionStrings:redis", "localhost:6379,abortConnect=false");
        // La API exige clave JWT al arrancar desde que se fusionó Tenants.
        builder.UseSetting("Jwt:SigningKey", "clave-de-test-con-al-menos-32-bytes-ok");
        // El Outbox revisa la tabla cada 200 ms para que los tests no esperen.
        builder.UseSetting("Incidents:Outbox:PollIntervalMilliseconds", "200");

        builder.ConfigureServices(services =>
        {
            services.AddSingleton(ReceivedEvents);
            services.AddScoped<IIntegrationEventHandler<IncidentReportedIntegrationEvent>, RecordingHandler<IncidentReportedIntegrationEvent>>();
            services.AddScoped<IIntegrationEventHandler<IncidentStatusChangedIntegrationEvent>, RecordingHandler<IncidentStatusChangedIntegrationEvent>>();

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

    /// <summary>Cliente autenticado como <paramref name="userId"/> (claim sub) de <paramref name="tenantId"/> con el rol dado.</summary>
    public HttpClient CreateClientFor(Guid? tenantId, string role = TestRoles.Office, string? userId = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(TestAuthHandler.RoleHeader, role);
        client.DefaultRequestHeaders.Add(TestAuthHandler.UserHeader, userId ?? Guid.NewGuid().ToString());
        if (tenantId is not null)
        {
            client.DefaultRequestHeaders.Add(TestAuthHandler.TenantHeader, tenantId.Value.ToString());
        }

        return client;
    }

    public HttpClient CreateAnonymousClient() => CreateClient();

    private sealed class RecordingHandler<TEvent>(ConcurrentQueue<IIntegrationEvent> received) : IIntegrationEventHandler<TEvent>
        where TEvent : IIntegrationEvent
    {
        public Task HandleAsync(TEvent integrationEvent, CancellationToken ct)
        {
            received.Enqueue(integrationEvent);
            return Task.CompletedTask;
        }
    }
}

[CollectionDefinition(Name)]
public sealed class IncidentsApiCollection : ICollectionFixture<IncidentsApiFactory>
{
    public const string Name = "Incidents API";
}
