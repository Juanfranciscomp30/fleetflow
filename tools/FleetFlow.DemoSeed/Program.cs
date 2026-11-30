using FleetFlow.DemoSeed;

if (args.Length != 1 || !Uri.TryCreate(args[0], UriKind.Absolute, out var baseUrl))
{
    Console.Error.WriteLine("Uso: dotnet run --project tools/FleetFlow.DemoSeed -- <url-de-la-api>");
    return 1;
}

var password = Environment.GetEnvironmentVariable("DEMO_PASSWORD") is { Length: > 0 } fromEnv ? fromEnv : "Demo2026!";
using var http = new HttpClient { BaseAddress = baseUrl, Timeout = TimeSpan.FromMinutes(2) };

await new DemoDataSeeder(http, password).SeedAsync();
Console.WriteLine($"Datos de demo listos en {baseUrl}. Entra con {DemoDataSeeder.AdminEmail}.");
return 0;
