using FleetFlow.Api;
using FleetFlow.Api.Hosting;

var builder = WebApplication.CreateBuilder(args);

// Telemetría (OpenTelemetry), service discovery, resiliencia y health checks comunes.
builder.AddServiceDefaults();

// En Render las conexiones llegan como DATABASE_URL y REDIS_URL (spec 010).
builder.Configuration.AddRenderConnectionStrings();

// Infraestructura compartida. Los clientes de Aspire registran también sus health checks.
builder.AddNpgsqlDataSource(connectionName: "fleetflowdb");
builder.AddRedisClient(connectionName: "redis");

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

// Jobs en segundo plano (Hangfire sobre PostgreSQL). Los módulos registran sus jobs recurrentes.
builder.Services.AddFleetFlowBackgroundJobs();

// Cada módulo registra sus propios servicios.
builder.Services.AddFleetFlowModules(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();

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

app.Run();

// Expuesto para WebApplicationFactory en los tests de integración.
public partial class Program;
