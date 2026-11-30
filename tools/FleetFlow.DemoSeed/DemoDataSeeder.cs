namespace FleetFlow.DemoSeed;

/// <summary>Crea (o completa) la empresa de demo a través de la API pública. Idempotente (spec 011).</summary>
public sealed class DemoDataSeeder(HttpClient http, string password)
{
    public const string AdminEmail = "admin@autocaresdemo.es";
    public const string CompanyName = "Autocares Demo S.L.";

    public Task SeedAsync(CancellationToken cancellationToken = default)
    {
        _ = (http, password);
        throw new NotImplementedException();
    }
}
