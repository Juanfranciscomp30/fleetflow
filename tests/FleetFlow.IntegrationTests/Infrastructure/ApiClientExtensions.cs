using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace FleetFlow.IntegrationTests.Infrastructure;

public sealed record RegisterTenantResponse(Guid TenantId, Guid AdminUserId);
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);
public sealed record CreateUserResponse(Guid UserId);
public sealed record MeResponse(Guid UserId, string Email, string FullName, string Role, Guid TenantId, string CompanyName);
public sealed record UserResponse(Guid Id, string Email, string FullName, string Role);

public static class TestData
{
    public const string Password = "Fleet1234";

    public static string UniqueEmail(string prefix) => $"{prefix}-{Guid.NewGuid():N}@test.es";

    /// <summary>CIF con formato válido (letra B + 8 dígitos) y prácticamente único.</summary>
    public static string UniqueTaxId() => $"B{Random.Shared.Next(10_000_000, 99_999_999)}";

    public static string UniqueCompanyName() => $"Autocares {Guid.NewGuid():N}";

    public static object TenantBody(string? companyName = null, string? taxId = null, string? adminEmail = null, string? adminPassword = null) => new
    {
        companyName = companyName ?? UniqueCompanyName(),
        taxId = taxId ?? UniqueTaxId(),
        adminEmail = adminEmail ?? UniqueEmail("admin"),
        adminPassword = adminPassword ?? Password,
        adminFullName = "Admin Test",
    };
}

public static class ApiClientExtensions
{
    public static async Task<RegisterTenantResponse> RegisterTenantAsync(this HttpClient client, string adminEmail, string? companyName = null)
    {
        var response = await client.PostAsJsonAsync("/api/tenants", TestData.TenantBody(companyName: companyName, adminEmail: adminEmail));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RegisterTenantResponse>())!;
    }

    public static async Task<LoginResponse> LoginAsync(this HttpClient client, string email, string password = TestData.Password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LoginResponse>())!;
    }

    public static async Task AuthenticateAsync(this HttpClient client, string email)
    {
        var login = await client.LoginAsync(email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
    }

    /// <summary>Crea un usuario con el cliente actual (que debe estar autenticado como Admin).</summary>
    public static async Task<Guid> CreateUserAsync(this HttpClient client, string email, string role)
    {
        var response = await client.PostAsJsonAsync("/api/users", new { email, password = TestData.Password, fullName = $"Usuario {role}", role });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateUserResponse>())!.UserId;
    }

    /// <summary>Registra una empresa y devuelve un cliente autenticado como su Admin.</summary>
    public static async Task<(HttpClient Client, RegisterTenantResponse Tenant, string AdminEmail)> CreateAdminClientAsync(this FleetFlowApiFactory factory)
    {
        var client = factory.CreateClient();
        var adminEmail = TestData.UniqueEmail("admin");
        var tenant = await client.RegisterTenantAsync(adminEmail);
        await client.AuthenticateAsync(adminEmail);
        return (client, tenant, adminEmail);
    }

    /// <summary>Crea con el Admin dado un usuario del rol indicado y devuelve un cliente autenticado como él.</summary>
    public static async Task<HttpClient> CreateClientWithRoleAsync(this FleetFlowApiFactory factory, HttpClient adminClient, string role)
    {
        var email = TestData.UniqueEmail(role.ToLowerInvariant());
        await adminClient.CreateUserAsync(email, role);
        var client = factory.CreateClient();
        await client.AuthenticateAsync(email);
        return client;
    }
}
