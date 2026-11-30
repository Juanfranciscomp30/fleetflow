using FleetFlow.Api;
using FleetFlow.Api.Hosting;
using FleetFlow.SharedKernel.MultiTenancy;

var builder = WebApplication.CreateBuilder(args);

// Telemetría (OpenTelemetry), service discovery, resiliencia y health checks comunes.
builder.AddServiceDefaults();

// En Render las conexiones llegan como DATABASE_URL y REDIS_URL (spec 010).
builder.Configuration.AddRenderConnectionStrings();

// Infraestructura compartida. Los clientes de Aspire registran también sus health checks.
builder.AddNpgsqlDataSource(connectionName: "fleetflowdb");
builder.AddRedisClient(connectionName: "redis");

// SignalR (mapa en tiempo real, spec 007). Con Redis como backplane, un mensaje llega a los clientes
// conectados a cualquier instancia de la API.
var signalR = builder.Services.AddSignalR();
if (builder.Configuration.GetConnectionString("redis") is { Length: > 0 } redisConnection)
{
    signalR.AddStackExchangeRedis(redisConnection, options =>
        options.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("fleetflow"));
}

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

// Empresa de la petición (claim tenant_id del JWT) e interceptor de TenantId para los DbContext.
builder.Services.AddTenantContext();

// Jobs en segundo plano (Hangfire sobre PostgreSQL). Los módulos registran sus jobs recurrentes.
builder.Services.AddFleetFlowBackgroundJobs();

// Cada módulo registra sus propios servicios (Tenants añade la autenticación JWT).
builder.Services.AddFleetFlowModules(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();
// Los 4xx sin cuerpo (401, 403, 404...) también salen como ProblemDetails.
app.UseStatusCodePages();

app.UseAuthentication();
app.UseAuthorization();

// Frontend Angular (wwwroot) servido por la propia API (spec 010).
app.UseFrontendStaticFiles();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// /health (readiness) y /alive (liveness).
app.MapDefaultEndpoints();

// Panel de Hangfire (solo Development).
app.MapFleetFlowJobsDashboard();

// Cada módulo expone sus endpoints bajo /api/{modulo}.
app.MapFleetFlowModules();

// Rutas de Angular → index.html; /api inexistente → 404.
app.MapFrontendFallback();

// Arranque de cada módulo (migraciones).
await app.InitializeFleetFlowModulesAsync();

await app.RunAsync();

// Expuesto para WebApplicationFactory en los tests de integración.
public partial class Program;
