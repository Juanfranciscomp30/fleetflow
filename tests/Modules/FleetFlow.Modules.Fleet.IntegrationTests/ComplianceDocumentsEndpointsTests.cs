using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.RegularExpressions;
using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace FleetFlow.Modules.Fleet.IntegrationTests;

/// <summary>Spec 022 · Caducidades de vehículos y conductores. Un test (o más) por criterio de aceptación.</summary>
[Collection(FleetApiCollection.Name)]
public sealed partial class ComplianceDocumentsEndpointsTests(FleetApiFactory factory)
{
    private const string Url = "/api/fleet/documents";
    private const string Password = "Secreta123";
    private const string ReminderJobId = "fleet:compliance-reminders";

    private static readonly DateOnly Today = FleetApiFactory.Today;

    // Cada test usa empresas nuevas: comparten base de datos pero no datos.
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    // ---------- CA-1 ----------

    [Fact]
    public async Task CA1_alta_de_la_itv_de_un_vehiculo_devuelve_201_con_location_y_estado_expiring()
    {
        var office = factory.CreateClientFor(_tenantA);
        var vehicle = await CreateVehicleAsync(office, "1111AAA");

        var response = await office.PostAsJsonAsync(Url, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(20), "ITV-2026-001"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<ComplianceDocumentDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(ComplianceDocumentType.Itv, created.Type);
        Assert.Equal(vehicle.Id, created.VehicleId);
        Assert.Equal("1111AAA", created.VehiclePlate);
        Assert.Null(created.DriverUserId);
        Assert.Equal("ITV-2026-001", created.Reference);
        Assert.Equal(Today.AddDays(20), created.ExpiresOn);
        Assert.Equal(ComplianceStatus.Expiring, created.Status);
        Assert.Equal(20, created.DaysLeft);
        Assert.Equal($"{Url}/{created.Id}", response.Headers.Location?.OriginalString);
    }

    // ---------- CA-2 ----------

    public static TheoryData<string, string[]> InvalidRequests => new()
    {
        { """{"type":"Itv","expiresOn":"2027-01-10"}""", ["VehicleId"] },
        { """{"type":"Cap","expiresOn":"2027-01-10"}""", ["DriverUserId"] },
        { """{"type":"Insurance","vehicleId":"0194a3b4-0000-7000-8000-000000000001"}""", ["ExpiresOn"] },
        { """{"type":"DrivingLicence"}""", ["DriverUserId", "ExpiresOn"] },
        { """{"vehicleId":"0194a3b4-0000-7000-8000-000000000001","expiresOn":"2027-01-10"}""", ["Type"] },
        { """{"type":"Itv","vehicleId":"0194a3b4-0000-7000-8000-000000000001","driverUserId":"0194a3b4-0000-7000-8000-000000000002","expiresOn":"2027-01-10"}""", ["DriverUserId"] },
        { $$"""{"type":"Itv","vehicleId":"0194a3b4-0000-7000-8000-000000000001","expiresOn":"2027-01-10","reference":"{{new string('X', 51)}}"}""", ["Reference"] },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task CA2_alta_sin_titular_o_sin_caducidad_devuelve_400_con_un_error_por_campo(string body, string[] invalidFields)
    {
        var office = factory.CreateClientFor(_tenantA);

        var response = await office.PostAsync(Url, new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.NotNull(problem);
        Assert.Equivalent(invalidFields, problem.Errors.Keys, strict: true);
        Assert.Empty(await ListAsync(office));
    }

    // ---------- CA-3 ----------

    [Fact]
    public async Task CA3_caducado_ayer_es_expired_a_30_dias_expiring_y_a_31_dias_ok()
    {
        var office = factory.CreateClientFor(_tenantA);
        var vehicle = await CreateVehicleAsync(office, "3333CCC");
        var expired = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(-1)));
        var expiring = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Insurance, vehicle.Id, Today.AddDays(30)));
        var ok = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Tachograph, vehicle.Id, Today.AddDays(31)));

        var all = await ListAsync(office);

        Assert.Equal(ComplianceStatus.Expired, all.Single(d => d.Id == expired.Id).Status);
        Assert.Equal(ComplianceStatus.Expiring, all.Single(d => d.Id == expiring.Id).Status);
        Assert.Equal(ComplianceStatus.Ok, all.Single(d => d.Id == ok.Id).Status);
        Assert.Equal([-1, 30, 31], all.OrderBy(d => d.ExpiresOn).Select(d => d.DaysLeft));
    }

    [Fact]
    public async Task CA3_el_listado_se_puede_filtrar_por_estado()
    {
        var office = factory.CreateClientFor(_tenantA);
        var vehicle = await CreateVehicleAsync(office, "3333DDD");
        var expired = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(-1)));
        var expiring = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Insurance, vehicle.Id, Today));
        var ok = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Tachograph, vehicle.Id, Today.AddDays(31)));

        Assert.Equal([expired.Id], (await ListAsync(office, "?status=Expired")).Select(d => d.Id));
        Assert.Equal([expiring.Id], (await ListAsync(office, "?status=Expiring")).Select(d => d.Id));
        Assert.Equal([ok.Id], (await ListAsync(office, "?status=Ok")).Select(d => d.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await office.GetAsync($"{Url}?status=Rojo")).StatusCode);
    }

    // ---------- CA-4 ----------

    [Fact]
    public async Task CA4_otra_itv_activa_para_el_mismo_vehiculo_devuelve_409_y_se_renueva_editando_la_fecha()
    {
        var office = factory.CreateClientFor(_tenantA);
        var vehicle = await CreateVehicleAsync(office, "4444DDD");
        var itv = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(5)));

        var duplicate = await office.PostAsJsonAsync(Url, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(370)));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);

        var renewed = await office.PutAsJsonAsync($"{Url}/{itv.Id}", VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(370), "ITV-2027"));
        Assert.Equal(HttpStatusCode.OK, renewed.StatusCode);
        var dto = await renewed.Content.ReadFromJsonAsync<ComplianceDocumentDto>();
        Assert.Equal((itv.Id, Today.AddDays(370), "ITV-2027", ComplianceStatus.Ok), (dto!.Id, dto.ExpiresOn, dto.Reference, dto.Status));
        Assert.Single(await ListAsync(office));
    }

    [Fact]
    public async Task CA4_tras_dar_de_baja_la_itv_se_puede_dar_de_alta_otra()
    {
        var office = factory.CreateClientFor(_tenantA);
        var vehicle = await CreateVehicleAsync(office, "4444EEE");
        var itv = await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(5)));

        var deleted = await office.DeleteAsync($"{Url}/{itv.Id}");
        var again = await office.PostAsJsonAsync(Url, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(200)));

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
        Assert.Equal([Today.AddDays(200)], (await ListAsync(office)).Select(d => d.ExpiresOn));
    }

    // ---------- CA-5 ----------

    [Fact]
    public async Task CA5_el_conductor_ve_solo_los_suyos_en_mine_y_403_en_el_listado_de_la_empresa()
    {
        var company = await RegisterCompanyAsync();
        var office = factory.CreateClientFor(company.TenantId);
        var driver = await CreateUserAsync(company.TenantId, "Driver");
        var otherDriver = await CreateUserAsync(company.TenantId, "Driver");
        var licence = await CreateDocumentAsync(office, DriverDoc(ComplianceDocumentType.DrivingLicence, driver, Today.AddDays(400)));
        var cap = await CreateDocumentAsync(office, DriverDoc(ComplianceDocumentType.Cap, driver, Today.AddDays(10)));
        await CreateDocumentAsync(office, DriverDoc(ComplianceDocumentType.Cap, otherDriver, Today.AddDays(10)));
        var vehicle = await CreateVehicleAsync(office, "5555EEE");
        await CreateDocumentAsync(office, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(10)));
        var driverClient = factory.CreateClientFor(company.TenantId, "Driver", driver);

        var mine = (await driverClient.GetFromJsonAsync<List<ComplianceDocumentDto>>($"{Url}/mine"))!;
        var all = await driverClient.GetAsync(Url);

        Assert.Equivalent(new[] { licence.Id, cap.Id }, mine.Select(d => d.Id), strict: true);
        Assert.All(mine, d => Assert.Equal(driver, d.DriverUserId));
        Assert.Equal(ComplianceStatus.Expiring, mine.Single(d => d.Id == cap.Id).Status);
        Assert.Equal(HttpStatusCode.Forbidden, all.StatusCode);
    }

    [Fact]
    public async Task CA5_mine_es_solo_para_conductores()
    {
        var response = await factory.CreateClientFor(_tenantA).GetAsync($"{Url}/mine");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    // ---------- CA-6 ----------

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

        var adminEmails = new[] { companyA.AdminEmail, EmailOf(secondAdmin) };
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

        Assert.DoesNotContain(factory.Smtp.Messages, m => m.To.Contains(EmailOf(officeUser)));
        Assert.DoesNotContain(factory.Smtp.Messages, m => m.To.Contains(companyC.AdminEmail));
    }

    // ---------- CA-7 ----------

    [Fact]
    public async Task CA7_un_usuario_de_otra_empresa_recibe_404_al_ver_editar_o_borrar_y_no_puede_asociar_un_vehiculo_ajeno()
    {
        var officeA = factory.CreateClientFor(_tenantA);
        var officeB = factory.CreateClientFor(_tenantB);
        var vehicle = await CreateVehicleAsync(officeA, "8888HHH");
        var itv = await CreateDocumentAsync(officeA, VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(20)));

        var get = await officeB.GetAsync($"{Url}/{itv.Id}");
        var put = await officeB.PutAsJsonAsync($"{Url}/{itv.Id}", VehicleDoc(ComplianceDocumentType.Itv, vehicle.Id, Today.AddDays(400)));
        var delete = await officeB.DeleteAsync($"{Url}/{itv.Id}");
        var associate = await officeB.PostAsJsonAsync(Url, VehicleDoc(ComplianceDocumentType.Insurance, vehicle.Id, Today.AddDays(20)));

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, associate.StatusCode);
        var problem = await associate.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["VehicleId"], problem!.Errors.Keys);
        Assert.Empty(await ListAsync(officeB));
        var stillThere = await officeA.GetFromJsonAsync<ComplianceDocumentDto>($"{Url}/{itv.Id}");
        Assert.Equal(Today.AddDays(20), stillThere!.ExpiresOn);
    }

    [Fact]
    public async Task CA7_no_se_puede_asociar_un_documento_a_un_conductor_de_otra_empresa()
    {
        var companyA = await RegisterCompanyAsync();
        var companyB = await RegisterCompanyAsync();
        var driverA = await CreateUserAsync(companyA.TenantId, "Driver");

        var response = await factory.CreateClientFor(companyB.TenantId)
            .PostAsJsonAsync(Url, DriverDoc(ComplianceDocumentType.Cap, driverA, Today.AddDays(20)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["DriverUserId"], problem!.Errors.Keys);
    }

    // ---------- utilidades ----------

    private sealed record Company(Guid TenantId, string AdminEmail);

    private sealed record RegisterResponse(Guid TenantId, Guid AdminUserId);

    private sealed record CreateUserResponse(Guid UserId);

    private readonly Dictionary<Guid, string> _emails = [];

    private string EmailOf(Guid userId) => _emails[userId];

    private static SaveComplianceDocumentRequest VehicleDoc(ComplianceDocumentType type, Guid vehicleId, DateOnly expiresOn, string? reference = null) =>
        new(type, vehicleId, null, reference, expiresOn);

    private static SaveComplianceDocumentRequest DriverDoc(ComplianceDocumentType type, Guid driverUserId, DateOnly expiresOn, string? reference = null) =>
        new(type, null, driverUserId, reference, expiresOn);

    private static async Task<VehicleDto> CreateVehicleAsync(HttpClient client, string plate)
    {
        var response = await client.PostAsJsonAsync("/api/fleet/vehicles", new SaveVehicleRequest(plate, "Mercedes", "Tourismo", 55));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<VehicleDto>())!;
    }

    private static async Task<ComplianceDocumentDto> CreateDocumentAsync(HttpClient client, SaveComplianceDocumentRequest request)
    {
        var response = await client.PostAsJsonAsync(Url, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ComplianceDocumentDto>())!;
    }

    private static async Task<List<ComplianceDocumentDto>> ListAsync(HttpClient client, string query = "") =>
        (await client.GetFromJsonAsync<List<ComplianceDocumentDto>>(Url + query))!;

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
