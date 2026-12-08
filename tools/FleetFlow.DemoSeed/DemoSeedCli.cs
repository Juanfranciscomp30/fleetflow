namespace FleetFlow.DemoSeed;

/// <summary>
/// Punto de entrada explícito: sin clase Program global, para no chocar con el Program de FleetFlow.Api
/// en los tests de integración que referencian ambos proyectos.
/// </summary>
internal static class DemoSeedCli
{
    public static async Task<int> Main(string[] args)
    {
        if (args.Length != 1 || !Uri.TryCreate(args[0], UriKind.Absolute, out var baseUrl))
        {
            await Console.Error.WriteLineAsync("Uso: dotnet run --project tools/FleetFlow.DemoSeed -- <url-de-la-api>");
            return 1;
        }

        var password = Environment.GetEnvironmentVariable("DEMO_PASSWORD") is { Length: > 0 } fromEnv ? fromEnv : "Demo2026!";
        using var http = new HttpClient { BaseAddress = baseUrl, Timeout = TimeSpan.FromMinutes(2) };

        var result = await new DemoDataSeeder(http, password).SeedAsync();
        Console.WriteLine($"Datos de demo listos en {baseUrl}. Entra con {DemoDataSeeder.AdminEmail}.");
        if (result.FamilyTrackingUrl is { } trackingUrl)
        {
            Console.WriteLine($"Enlace de seguimiento de la familia de Lucía Navarro: {new Uri(baseUrl, trackingUrl)}");
        }
        return 0;
    }
}
