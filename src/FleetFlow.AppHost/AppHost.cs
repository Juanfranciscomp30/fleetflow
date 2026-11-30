var builder = DistributedApplication.CreateBuilder(args);

// Infraestructura local: Aspire levanta los contenedores y pasa las cadenas de conexión a la API.
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("fleetflow-postgres-data")
    .WithPgAdmin();

var database = postgres.AddDatabase("fleetflowdb");

var redis = builder.AddRedis("redis");

builder.AddDotnetProject("api", "../FleetFlow.Api/FleetFlow.Api.csproj")
    .WithReference(database)
    .WithReference(redis)
    .WaitFor(database)
    .WaitFor(redis)
    .WithHttpHealthCheck("/health");

builder.Build().Run();
