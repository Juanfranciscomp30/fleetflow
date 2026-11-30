using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Incidents.Contracts;
using Microsoft.AspNetCore.Mvc;

namespace FleetFlow.Modules.Incidents.IntegrationTests;

/// <summary>Spec 005 · Incidencias con estados. Un test (o teoría) por criterio de aceptación (CA-5 está en los tests unitarios).</summary>
[Collection(IncidentsApiCollection.Name)]
public sealed class IncidentsEndpointsTests(IncidentsApiFactory factory)
{
    private const string Url = "/api/incidents";

    // Cada test usa empresas nuevas: comparten base de datos pero no datos.
    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    public static TheoryData<string, string> AllEndpoints() => new()
    {
        { "GET", Url },
        { "GET", $"{Url}/{Guid.NewGuid()}" },
        { "POST", Url },
        { "POST", $"{Url}/{Guid.NewGuid()}/status" },
    };

    [Fact]
    public async Task CA1_un_conductor_reporta_una_averia_y_recibe_201_abierta_con_location()
    {
        var vehicleId = await CreateVehicleAsync(_tenantA);
        var driver = factory.CreateClientFor(_tenantA, TestRoles.Driver, userId: "driver-1");

        var response = await driver.PostAsJsonAsync(Url, new ReportIncidentRequest(
            IncidentType.Breakdown, "  Pinchazo en la rueda trasera  ", "En la parada del colegio", vehicleId, null));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<IncidentDto>();
        Assert.NotNull(created);
        Assert.NotEqual(Guid.Empty, created.Id);
        Assert.Equal(IncidentType.Breakdown, created.Type);
        Assert.Equal("Pinchazo en la rueda trasera", created.Title);
        Assert.Equal("En la parada del colegio", created.Description);
        Assert.Equal(vehicleId, created.VehicleId);
        Assert.Equal(IncidentStatus.Open, created.Status);
        Assert.Equal("driver-1", created.ReportedBy);
        Assert.Empty(created.History);
        Assert.Equal($"{Url}/{created.Id}", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task CA2_reporte_sin_datos_devuelve_400_con_un_error_por_campo_y_no_crea_nada()
    {
        var office = factory.CreateClientFor(_tenantA);

        var response = await office.PostAsJsonAsync(Url, new ReportIncidentRequest(null, " ", new string('x', 2001), null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Type", "Title", "Description", "VehicleId" }, problem!.Errors.Keys, strict: true);
        Assert.Empty(await ListAsync(office));
    }

    [Fact]
    public async Task CA2_titulo_de_mas_de_120_caracteres_devuelve_400()
    {
        var office = factory.CreateClientFor(_tenantA);

        var response = await office.PostAsJsonAsync(Url, new ReportIncidentRequest(IncidentType.Delay, new string('x', 121), null, null, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Title"], problem!.Errors.Keys);
    }

    [Fact]
    public async Task CA2_tipo_desconocido_devuelve_400()
    {
        var office = factory.CreateClientFor(_tenantA);

        var response = await office.PostAsJsonAsync(Url, new { type = "Meteorito", title = "Algo", routeId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CA3_vehiculo_de_otra_empresa_dado_de_baja_o_inexistente_devuelve_400_en_VehicleId()
    {
        var vehicleOfB = await CreateVehicleAsync(_tenantB);
        var deletedOfA = await CreateVehicleAsync(_tenantA);
        (await factory.CreateClientFor(_tenantA).DeleteAsync($"/api/fleet/vehicles/{deletedOfA}")).EnsureSuccessStatusCode();
        var office = factory.CreateClientFor(_tenantA);

        foreach (var vehicleId in new[] { vehicleOfB, deletedOfA, Guid.NewGuid() })
        {
            var response = await office.PostAsJsonAsync(Url, new ReportIncidentRequest(IncidentType.Breakdown, "Avería", null, vehicleId, null));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
            Assert.Equal(["VehicleId"], problem!.Errors.Keys);
        }

        Assert.Empty(await ListAsync(office));
    }

    [Fact]
    public async Task CA4_una_incidencia_solo_con_ruta_se_crea()
    {
        var routeId = Guid.NewGuid();

        var response = await factory.CreateClientFor(_tenantA).PostAsJsonAsync(
            Url, new ReportIncidentRequest(IncidentType.Delay, "Atasco en la A-7", null, null, routeId));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<IncidentDto>();
        Assert.Equal(routeId, created!.RouteId);
        Assert.Null(created.VehicleId);
    }

    [Fact]
    public async Task CA6_flujo_completo_abierta_en_curso_resuelta_con_historial()
    {
        var office = factory.CreateClientFor(_tenantA, userId: "office-1");
        var incident = await ReportAsync(office);
        Assert.Equal([IncidentStatus.InProgress, IncidentStatus.Closed], incident.AllowedTransitions);

        var inProgress = await ChangeStatusAsync(office, incident.Id, IncidentStatus.InProgress, null);
        Assert.Equal(HttpStatusCode.OK, inProgress.StatusCode);
        Assert.Equal(IncidentStatus.InProgress, (await inProgress.Content.ReadFromJsonAsync<IncidentDto>())!.Status);

        var resolved = await ChangeStatusAsync(office, incident.Id, IncidentStatus.Resolved, "Rueda cambiada por el taller");
        Assert.Equal(HttpStatusCode.OK, resolved.StatusCode);

        var detail = await office.GetFromJsonAsync<IncidentDto>($"{Url}/{incident.Id}");
        Assert.NotNull(detail);
        Assert.Equal(IncidentStatus.Resolved, detail.Status);
        Assert.Equal([IncidentStatus.Closed, IncidentStatus.InProgress], detail.AllowedTransitions.Order());
        Assert.Collection(
            detail.History,
            first => Assert.Equal((IncidentStatus.Open, IncidentStatus.InProgress, "office-1"), (first.From, first.To, first.ChangedBy)),
            second =>
            {
                Assert.Equal((IncidentStatus.InProgress, IncidentStatus.Resolved), (second.From, second.To));
                Assert.Equal("Rueda cambiada por el taller", second.Comment);
                Assert.True(second.ChangedAt >= detail.History[0].ChangedAt);
            });
    }

    [Fact]
    public async Task CA6_pasar_a_resuelta_sin_comentario_devuelve_400()
    {
        var office = factory.CreateClientFor(_tenantA);
        var incident = await ReportAsync(office);
        (await ChangeStatusAsync(office, incident.Id, IncidentStatus.InProgress, null)).EnsureSuccessStatusCode();

        var response = await ChangeStatusAsync(office, incident.Id, IncidentStatus.Resolved, "  ");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Comment"], problem!.Errors.Keys);
    }

    [Fact]
    public async Task CA7_transicion_invalida_devuelve_409_y_no_cambia_el_estado()
    {
        var office = factory.CreateClientFor(_tenantA);
        var open = await ReportAsync(office);
        var closed = await ReportAsync(office);
        (await ChangeStatusAsync(office, closed.Id, IncidentStatus.Closed, "Duplicada")).EnsureSuccessStatusCode();

        var openToResolved = await ChangeStatusAsync(office, open.Id, IncidentStatus.Resolved, "Arreglado");
        var closedToOpen = await ChangeStatusAsync(office, closed.Id, IncidentStatus.Open, null);
        var closedToInProgress = await ChangeStatusAsync(office, closed.Id, IncidentStatus.InProgress, null);

        Assert.Equal(HttpStatusCode.Conflict, openToResolved.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, closedToOpen.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, closedToInProgress.StatusCode);
        Assert.Equal(IncidentStatus.Open, (await office.GetFromJsonAsync<IncidentDto>($"{Url}/{open.Id}"))!.Status);
        Assert.Equal(IncidentStatus.Closed, (await office.GetFromJsonAsync<IncidentDto>($"{Url}/{closed.Id}"))!.Status);
    }

    [Fact]
    public async Task CA7_cambio_sin_estado_devuelve_400()
    {
        var office = factory.CreateClientFor(_tenantA);
        var incident = await ReportAsync(office);

        var response = await office.PostAsJsonAsync($"{Url}/{incident.Id}/status", new ChangeIncidentStatusRequest(null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equal(["Status"], problem!.Errors.Keys);
    }

    [Fact]
    public async Task CA8_listado_de_la_mas_reciente_a_la_mas_antigua_y_filtro_por_estado()
    {
        var office = factory.CreateClientFor(_tenantA);
        var first = await ReportAsync(office, "Primera");
        var second = await ReportAsync(office, "Segunda");
        var third = await ReportAsync(office, "Tercera");
        (await ChangeStatusAsync(office, second.Id, IncidentStatus.InProgress, null)).EnsureSuccessStatusCode();

        var all = await ListAsync(office);
        var open = await office.GetFromJsonAsync<List<IncidentSummaryDto>>($"{Url}?status=Open");

        Assert.Equal([third.Id, second.Id, first.Id], all.Select(i => i.Id));
        Assert.Equal([third.Id, first.Id], open!.Select(i => i.Id));
        Assert.Equal(IncidentStatus.InProgress, all.Single(i => i.Id == second.Id).Status);
    }

    [Fact]
    public async Task CA8_filtro_con_estado_desconocido_devuelve_400()
    {
        var response = await factory.CreateClientFor(_tenantA).GetAsync($"{Url}?status=Perdida");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CA9_el_conductor_solo_ve_las_suyas()
    {
        var driver1 = factory.CreateClientFor(_tenantA, TestRoles.Driver, userId: "driver-1");
        var driver2 = factory.CreateClientFor(_tenantA, TestRoles.Driver, userId: "driver-2");
        var own = await ReportAsync(driver1);
        var other = await ReportAsync(driver2);

        var list = await ListAsync(driver1);
        var otherDetail = await driver1.GetAsync($"{Url}/{other.Id}");
        var ownDetail = await driver1.GetAsync($"{Url}/{own.Id}");

        Assert.Equal([own.Id], list.Select(i => i.Id));
        Assert.Equal(HttpStatusCode.NotFound, otherDetail.StatusCode);
        Assert.Equal(HttpStatusCode.OK, ownDetail.StatusCode);
        Assert.Equal(2, (await ListAsync(factory.CreateClientFor(_tenantA))).Count);
    }

    [Fact]
    public async Task CA9_el_conductor_no_puede_cambiar_el_estado()
    {
        var driver = factory.CreateClientFor(_tenantA, TestRoles.Driver, userId: "driver-1");
        var own = await ReportAsync(driver);

        var response = await ChangeStatusAsync(driver, own.Id, IncidentStatus.Closed, "Ya está");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CA10_aislamiento_multiempresa()
    {
        var officeA = factory.CreateClientFor(_tenantA);
        var officeB = factory.CreateClientFor(_tenantB);
        var incidentOfA = await ReportAsync(officeA);

        var detail = await officeB.GetAsync($"{Url}/{incidentOfA.Id}");
        var change = await ChangeStatusAsync(officeB, incidentOfA.Id, IncidentStatus.Closed, "Intruso");

        Assert.Equal(HttpStatusCode.NotFound, detail.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, change.StatusCode);
        Assert.Empty(await ListAsync(officeB));
        Assert.Equal(IncidentStatus.Open, (await officeA.GetFromJsonAsync<IncidentDto>($"{Url}/{incidentOfA.Id}"))!.Status);
    }

    [Fact]
    public async Task CA10_el_tenantId_del_cuerpo_se_ignora()
    {
        var officeA = factory.CreateClientFor(_tenantA);

        var response = await officeA.PostAsJsonAsync(Url, new
        {
            tenantId = _tenantB,
            type = "Delay",
            title = "Retraso",
            routeId = Guid.NewGuid(),
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Single(await ListAsync(officeA));
        Assert.Empty(await ListAsync(factory.CreateClientFor(_tenantB)));
    }

    [Theory]
    [MemberData(nameof(AllEndpoints))]
    public async Task CA11_sin_autenticar_devuelve_401(string method, string url)
    {
        var response = await SendAsync(factory.CreateAnonymousClient(), method, url);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(AllEndpoints))]
    public async Task CA11_usuario_sin_tenant_id_devuelve_403(string method, string url)
    {
        var response = await SendAsync(factory.CreateClientFor(tenantId: null, role: TestRoles.Admin), method, url);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CA11_rol_admin_tiene_acceso()
    {
        var response = await factory.CreateClientFor(_tenantA, role: TestRoles.Admin).GetAsync(Url);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CA12_reportar_y_cambiar_de_estado_publica_eventos_por_outbox()
    {
        var vehicleId = await CreateVehicleAsync(_tenantA);
        var office = factory.CreateClientFor(_tenantA);
        var response = await office.PostAsJsonAsync(Url, new ReportIncidentRequest(IncidentType.Accident, "Golpe en el parking", null, vehicleId, null));
        var incident = (await response.Content.ReadFromJsonAsync<IncidentDto>())!;
        (await ChangeStatusAsync(office, incident.Id, IncidentStatus.InProgress, null)).EnsureSuccessStatusCode();

        var reported = await WaitForEventAsync<IncidentReportedIntegrationEvent>(e => e.IncidentId == incident.Id);
        var changed = await WaitForEventAsync<IncidentStatusChangedIntegrationEvent>(e => e.IncidentId == incident.Id);

        Assert.Equal(_tenantA, reported.TenantId);
        Assert.Equal(IncidentType.Accident, reported.Type);
        Assert.Equal("Golpe en el parking", reported.Title);
        Assert.Equal(vehicleId, reported.VehicleId);
        Assert.NotEqual(Guid.Empty, reported.EventId);
        Assert.Equal(_tenantA, changed.TenantId);
        Assert.Equal((IncidentStatus.Open, IncidentStatus.InProgress), (changed.From, changed.To));
        Assert.Equal(0, await PendingOutboxMessagesForAsync(incident.Id));
    }

    private async Task<TEvent> WaitForEventAsync<TEvent>(Func<TEvent, bool> match)
    {
        var deadline = DateTime.UtcNow.AddSeconds(15);
        while (DateTime.UtcNow < deadline)
        {
            if (factory.ReceivedEvents.OfType<TEvent>().FirstOrDefault(match) is { } found)
            {
                return found;
            }

            await Task.Delay(100);
        }

        throw new Xunit.Sdk.XunitException($"No llegó ningún {typeof(TEvent).Name} en 15 s.");
    }

    /// <summary>Mensajes del Outbox de esta incidencia que aún no se han procesado (consulta directa a la tabla).</summary>
    private async Task<long> PendingOutboxMessagesForAsync(Guid incidentId)
    {
        // El consumidor recibe el evento justo antes de que se marque como procesado: se da un margen.
        var deadline = DateTime.UtcNow.AddSeconds(5);
        long pending;
        do
        {
            await using var connection = new Npgsql.NpgsqlConnection(factory.ConnectionString);
            await connection.OpenAsync();
            await using var command = new Npgsql.NpgsqlCommand(
                """SELECT count(*) FROM incidents.outbox_messages WHERE "ProcessedAt" IS NULL AND "Content" LIKE @id""", connection);
            command.Parameters.AddWithValue("id", $"%{incidentId}%");
            pending = (long)(await command.ExecuteScalarAsync())!;
            if (pending == 0)
            {
                break;
            }

            await Task.Delay(100);
        }
        while (DateTime.UtcNow < deadline);

        return pending;
    }

    private async Task<Guid> CreateVehicleAsync(Guid tenantId)
    {
        var plate = $"T{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        var response = await factory.CreateClientFor(tenantId).PostAsJsonAsync("/api/fleet/vehicles", new SaveVehicleRequest(plate, "Irizar", "i6", 55));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<VehicleDto>())!.Id;
    }

    private static async Task<IncidentDto> ReportAsync(HttpClient client, string title = "Retraso de 10 minutos")
    {
        var response = await client.PostAsJsonAsync(Url, new ReportIncidentRequest(IncidentType.Delay, title, null, null, Guid.NewGuid()));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IncidentDto>())!;
    }

    private static Task<HttpResponseMessage> ChangeStatusAsync(HttpClient client, Guid id, IncidentStatus status, string? comment) =>
        client.PostAsJsonAsync($"{Url}/{id}/status", new ChangeIncidentStatusRequest(status, comment));

    private static async Task<List<IncidentSummaryDto>> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<List<IncidentSummaryDto>>(Url))!;

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string method, string url) => method switch
    {
        "GET" => client.GetAsync(url),
        "POST" when url.EndsWith("/status", StringComparison.Ordinal) =>
            client.PostAsJsonAsync(url, new ChangeIncidentStatusRequest(IncidentStatus.Closed, null)),
        "POST" => client.PostAsJsonAsync(url, new ReportIncidentRequest(IncidentType.Delay, "Retraso", null, null, Guid.NewGuid())),
        _ => throw new ArgumentOutOfRangeException(nameof(method)),
    };
}
