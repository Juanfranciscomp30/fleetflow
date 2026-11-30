using FleetFlow.Api;

var builder = WebApplication.CreateBuilder(args);

// Telemetría (OpenTelemetry), service discovery, resiliencia y health checks comunes.
builder.AddServiceDefaults();

// Infraestructura compartida. Los clientes de Aspire registran también sus health checks.
builder.AddNpgsqlDataSource(connectionName: "fleetflowdb");
builder.AddRedisClient(connectionName: "redis");

// SignalR (mapa en tiempo real, spec 005). Con Redis como backplane, un mensaje llega a los clientes
// conectados a cualquier instancia de la API.
var signalR = builder.Services.AddSignalR();
if (builder.Configuration.GetConnectionString("redis") is { Length: > 0 } redisConnection)
{
    signalR.AddStackExchangeRedis(redisConnection, options =>
        options.Configuration.ChannelPrefix = StackExchange.Redis.RedisChannel.Literal("fleetflow"));
}

builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();

// Cada módulo registra sus propios servicios.
builder.Services.AddFleetFlowModules(builder.Configuration);

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// /health (readiness) y /alive (liveness).
app.MapDefaultEndpoints();

// Cada módulo expone sus endpoints bajo /api/{modulo}.
app.MapFleetFlowModules();

app.Run();

// Expuesto para WebApplicationFactory en los tests de integración.
public partial class Program;
