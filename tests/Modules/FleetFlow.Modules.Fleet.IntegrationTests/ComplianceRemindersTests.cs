using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Fleet.IntegrationTests;

/// <summary>Spec 022 · CA-6: aviso diario de caducidades por correo a los Admin de cada empresa.</summary>
[Collection(FleetApiCollection.Name)]
public sealed partial class ComplianceRemindersTests(FleetApiFactory factory)
{
    private const string Url = "/api/fleet/documents";
    private const string Password = "Secreta123";
    private const string ReminderJobId = "fleet:compliance-reminders";

    private static readonly DateOnly Today = FleetApiFactory.Today;

    private readonly Dictionary<Guid, string> _emails = [];

    [Fact]
    public void CA6_el_aviso_diario_esta_registrado_en_hangfire_a_las_7()
    {
        using var connection = factory.Services.GetRequiredService<JobStorage>().GetConnection();

        var job = Assert.Single(connection.GetRecurringJobs(), j => j.Id == ReminderJobId);
        Assert.Equal("0 7 * * *", job.Cron);
        Assert.Equal("Europe/Madrid", job.TimeZoneId);
    }

    [Fact]
    public async Task CA6_el_job_diario_envia_un_unico_correo_a_cada_admin_y_ninguno_si_nada_caduca_en_30_7_o_0_dias()
    {
        // Empresa A: un documento a 7 días y otro a 30 (avisan), y uno a 10 días (no avisa).
        var companyA = await RegisterCompanyAsync();
        var secondAdmin = await CreateUserAsync(companyA.TenantId, "Admin");
        var officeUser = await CreateUserAsync(companyA.TenantId, "Office");
        var officeA = factory.CreateClientFor(companyA.TenantId);
        var vehicle = await CreateVehicleAsync(officeA, "6666FFF");
        await CreateDocumentAsync(officeA, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(7), "ITV-7D"));
        await CreateDocumentAsync(officeA, VehicleDoc(ComplianceDocumentType.Insurance, vehicle.Id, Today.AddDays(30), "POLIZA-30D"));
        await CreateDocumentAsync(officeA, VehicleDoc(ComplianceDocumentType.Tachograph, vehicle.Id, Today.AddDays(10), "TACO-10D"));

        // Empresa C: solo un documento a 10 días, así que no recibe correo.
        var companyC = await RegisterCompanyAsync();
        var officeC = factory.CreateClientFor(companyC.TenantId);
        var vehicleC = await CreateVehicleAsync(officeC, "7777GGG");
        await CreateDocumentAsync(officeC, VehicleDoc(ComplianceDocumentType.Itv, vehicleC.Id, Today.AddDays(10)));

        factory.Services.GetRequiredService<IRecurringJobManager>().Trigger(ReminderJobId);

        var adminEmails = new[] { companyA.AdminEmail, _emails[secondAdmin] };
        var received = await WaitForAsync(
            () => adminEmails.All(e => factory.Smtp.Messages.Any(m => m.To.Contains(e))) ? true : (bool?)null,
            TimeSpan.FromSeconds(60));
        Assert.True(received, "Los dos Admin de la empresa A deberían haber recibido el aviso.");

        // Margen para que llegue cualquier correo de más (duplicado o de otra empresa).
        await Task.Delay(TimeSpan.FromSeconds(3));
        foreach (var email in adminEmails)
        {
            var message = Assert.Single(factory.Smtp.Messages, m => m.To.Contains(email));
            var body = DecodeBody(message.Raw);
            Assert.Contains("6666FFF", body, StringComparison.Ordinal);
            Assert.Contains("ITV-7D", body, StringComparison.Ordinal);
            Assert.Contains("POLIZA-30D", body, StringComparison.Ordinal);
            Assert.DoesNotContain("TACO-10D", body, StringComparison.Ordinal);
        }

        Assert.DoesNotContain(factory.Smtp.Messages, m => m.To.Contains(_emails[officeUser]));
        Assert.DoesNotContain(factory.Smtp.Messages, m => m.To.Contains(companyC.AdminEmail));
    }

    // ---------- utilidades ----------

    private sealed record Company(Guid TenantId, string AdminEmail);

    private sealed record RegisterResponse(Guid TenantId, Guid AdminUserId);

    private sealed record CreateUserResponse(Guid UserId);

    private static SaveComplianceDocumentRequest VehicleDoc(ComplianceDocumentType type, Guid vehicleId, DateOnly expiresOn, string? reference = null) =>
        new(type, vehicleId, null, reference, expiresOn);

    private static async Task<VehicleDto> CreateVehicleAsync(HttpClient client, string plate)
    {
        var response = await client.PostAsJsonAsync("/api/fleet/vehicles", new SaveVehicleRequest(plate, "Mercedes", "Tourismo", 55));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VehicleDto>())!;
    }

    private static async Task CreateDocumentAsync(HttpClient client, SaveComplianceDocumentRequest request)
    {
        var response = await client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    /// <summary>Registra una empresa real en Tenants (su Admin recibe los avisos por correo).</summary>
    private async Task<Company> RegisterCompanyAsync()
    {
        var email = $"admin-{Guid.NewGuid():N}@example.com";
        var taxId = $"B{Random.Shared.Next(10_000_000, 99_999_999)}";
        var response = await factory.CreateAnonymousClient().PostAsJsonAsync("/api/tenants", new
        {
            companyName = "Autocares Test",
            taxId,
            adminEmail = email,
            adminPassword = Password,
            adminFullName = "Admin Test",
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<RegisterResponse>())!;
        _emails[created.AdminUserId] = email;
        return new Company(created.TenantId, email);
    }

    /// <summary>Crea un usuario real de la empresa con el rol dado y devuelve su Id.</summary>
    private async Task<Guid> CreateUserAsync(Guid tenantId, string role)
    {
        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid():N}@example.com";
        var response = await factory.CreateClientFor(tenantId, "Admin").PostAsJsonAsync("/api/users", new
        {
            email,
            password = Password,
            fullName = $"{role} Test",
            role,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var userId = (await response.Content.ReadFromJsonAsync<CreateUserResponse>())!.UserId;
        _emails[userId] = email;
        return userId;
    }

    private static async Task<T?> WaitForAsync<T>(Func<T?> probe, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            if (probe() is { } value)
            {
                return value;
            }

            await Task.Delay(250);
        }

        return probe();
    }

    /// <summary>Cuerpo de texto del correo MIME, decodificado (base64 o quoted-printable).</summary>
    private static string DecodeBody(string raw)
    {
        var split = raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        var headers = raw[..split];
        var body = raw[(split + 4)..];
        if (headers.Contains("Content-Transfer-Encoding: base64", StringComparison.OrdinalIgnoreCase))
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(Regex.Replace(body, @"\s", string.Empty)));
        }

        if (headers.Contains("Content-Transfer-Encoding: quoted-printable", StringComparison.OrdinalIgnoreCase))
        {
            var bytes = new List<byte>();
            var text = body.Replace("=\r\n", string.Empty, StringComparison.Ordinal);
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '=' && i + 2 < text.Length && IsHex().IsMatch(text.Substring(i + 1, 2)))
                {
                    bytes.Add(Convert.ToByte(text.Substring(i + 1, 2), 16));
                    i += 2;
                }
                else
                {
                    bytes.AddRange(Encoding.UTF8.GetBytes(text[i].ToString()));
                }
            }

            return Encoding.UTF8.GetString([.. bytes]);
        }

        return body;
    }

    [GeneratedRegex("^[0-9A-Fa-f]{2}$")]
    private static partial Regex IsHex();
}
