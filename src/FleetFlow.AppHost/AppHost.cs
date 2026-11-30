var builder = DistributedApplication.CreateBuilder(args);

// Infraestructura local: Aspire levanta los contenedores y pasa las cadenas de conexión a la API.
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("fleetflow-postgres-data")
    .WithPgAdmin();

var database = postgres.AddDatabase("fleetflowdb");

var redis = builder.AddRedis("redis");

// Clave de firma del JWT: se genera una vez y se guarda en los user-secrets del AppHost (nunca en appsettings).
var jwtSigningKey = builder.AddParameter(
    "jwt-signing-key",
    new GenerateParameterDefault { MinLength = 64, Special = false },
    secret: true,
    persist: true);

builder.AddDotnetProject("api", "../FleetFlow.Api/FleetFlow.Api.csproj")
    .WithReference(database)
    .WithReference(redis)
    .WithEnvironment("Jwt__SigningKey", jwtSigningKey)
    .WaitFor(database)
    .WaitFor(redis)
    .WithHttpHealthCheck("/health");

builder.Build().Run();
