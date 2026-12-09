using System.Net;
using System.Net.Http.Json;
using System.Text;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using Microsoft.AspNetCore.Mvc;
using Npgsql;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 025 · Aviso de retraso a las familias de la ruta (CA-1 a CA-7; CA-8 es del frontend).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class FamilyNoticeTests(RoutesApiFactory factory)
{
    private const string TrafficMessage = "Retraso por tráfico en la V-21";

    private readonly Guid _tenantA = Guid.NewGuid();

    private static string NoticeUrl(Guid incidentId) => $"/api/incidents/{incidentId}/family-notice";

    [Fact]
    public async Task CA1_avisar_de_un_retraso_da_202_con_las_familias_con_correo_y_envia_los_correos()
    {
        var scenario = await ScenarioAsync();
        var incident = await ReportAsync(IncidentType.Delay, scenario.Route.Id);

        var response = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest(TrafficMessage, 20));

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var sent = await response.Content.ReadFromJsonAsync<FamilyNoticeSentDto>();
        Assert.Equal(2, sent!.Recipients);
        Assert.NotNull(await WaitForEmailAsync(scenario.EmailWithLink, TimeSpan.FromSeconds(15)));
        Assert.NotNull(await WaitForEmailAsync(scenario.EmailWithoutLink, TimeSpan.FromSeconds(15)));
    }

    [Fact]
    public async Task CA2_una_incidencia_de_tipo_pasajero_o_sin_ruta_da_409_y_no_se_envia_nada()
    {
        var scenario = await ScenarioAsync();
        var passengerIncident = await ReportAsync(IncidentType.Passenger, scenario.Route.Id);
        var withoutRoute = await ReportAsync(IncidentType.Delay, routeId: null, vehicleId: await CreateVehicleAsync());

        var byType = await Office().PostAsJsonAsync(NoticeUrl(passengerIncident.Id), new SendFamilyNoticeRequest(TrafficMessage, 20));
        var byRoute = await Office().PostAsJsonAsync(NoticeUrl(withoutRoute.Id), new SendFamilyNoticeRequest(TrafficMessage, 20));

        Assert.Equal(HttpStatusCode.Conflict, byType.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, byRoute.StatusCode);
        Assert.Null(await WaitForEmailAsync(scenario.EmailWithLink, TimeSpan.FromSeconds(3)));
        Assert.Equal(0L, await NoticeCountAsync(passengerIncident.Id) + await NoticeCountAsync(withoutRoute.Id));
    }

    [Fact]
    public async Task CA3_mensaje_corto_o_minutos_fuera_de_rango_dan_400_con_un_error_por_campo()
    {
        var scenario = await ScenarioAsync();
        var incident = await ReportAsync(IncidentType.Breakdown, scenario.Route.Id);

        var both = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest("Tarde", 4));
        var tooMany = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest(TrafficMessage, 181));
        var empty = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest(null, null));

        Assert.Equal(HttpStatusCode.BadRequest, both.StatusCode);
        var problem = await both.Content.ReadFromJsonAsync<ValidationProblemDetails>();
        Assert.Equivalent(new[] { "Message", "DelayMinutes" }, problem!.Errors.Keys, strict: true);

        Assert.Equal(HttpStatusCode.BadRequest, tooMany.StatusCode);
        Assert.Equal(["DelayMinutes"], (await tooMany.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(["Message"], (await empty.Content.ReadFromJsonAsync<ValidationProblemDetails>())!.Errors.Keys);
        Assert.Equal(0L, await NoticeCountAsync(incident.Id));
    }

    [Fact]
    public async Task CA4_con_un_aviso_de_hace_5_minutos_otro_aviso_da_429()
    {
        var scenario = await ScenarioAsync();
        var incident = await ReportAsync(IncidentType.Delay, scenario.Route.Id);
        var first = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest(TrafficMessage, 20));
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        await MoveNoticesBackAsync(incident.Id, TimeSpan.FromMinutes(5));

        var second = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest("Seguimos parados en la V-21", 30));

        Assert.Equal(HttpStatusCode.TooManyRequests, second.StatusCode);
        Assert.Equal(1L, await NoticeCountAsync(incident.Id));

        // Pasados 15 minutos se puede volver a avisar.
        await MoveNoticesBackAsync(incident.Id, TimeSpan.FromMinutes(11));
        var third = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest("Seguimos parados en la V-21", 30));
        Assert.Equal(HttpStatusCode.Accepted, third.StatusCode);
    }

    [Fact]
    public async Task CA5_el_enlace_de_la_familia_muestra_el_aviso_y_desaparece_al_resolver()
    {
        var scenario = await ScenarioAsync();
        var incident = await ReportAsync(IncidentType.Delay, scenario.Route.Id);
        await ChangeStatusAsync(incident.Id, IncidentStatus.InProgress);

        var response = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest(TrafficMessage, 20));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var withNotice = await WaitForPublicAsync(scenario.Link, state => state.Notice is not null);
        Assert.Equal(TrafficMessage, withNotice.Notice!.Message);
        Assert.Equal(20, withNotice.Notice.DelayMinutes);

        await ChangeStatusAsync(incident.Id, IncidentStatus.Resolved, "Tráfico despejado");

        var withoutNotice = await WaitForPublicAsync(scenario.Link, state => state.Notice is null);
        Assert.Null(withoutNotice.Notice);
    }

    [Fact]
    public async Task CA6_el_correo_lleva_empresa_ruta_mensaje_retraso_y_enlace_y_ningun_otro_dato_de_la_incidencia()
    {
        var companyName = $"Autocares Prueba {Guid.NewGuid():N}"[..30];
        await CreateTenantAsync(_tenantA, companyName);
        var scenario = await ScenarioAsync();
        var incident = await ReportAsync(
            IncidentType.Breakdown, scenario.Route.Id, title: "Avería del motor TITULO-INTERNO", description: "DESCRIPCION-INTERNA del taller");

        var response = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest(TrafficMessage, 20));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var email = await WaitForEmailAsync(scenario.EmailWithLink, TimeSpan.FromSeconds(15));
        Assert.NotNull(email);
        var body = BodyOf(email!);
        Assert.Contains(companyName, body, StringComparison.Ordinal);
        Assert.Contains(scenario.Route.Name, body, StringComparison.Ordinal);
        Assert.Contains(TrafficMessage, body, StringComparison.Ordinal);
        Assert.Contains("20 minutos", body, StringComparison.Ordinal);
        Assert.Contains(RoutesApiFactory.PublicBaseUrl + scenario.Link.Url, body, StringComparison.Ordinal);
        Assert.DoesNotContain("TITULO-INTERNO", email!.Raw, StringComparison.Ordinal);
        Assert.DoesNotContain("DESCRIPCION-INTERNA", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Pérez", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CA7_otra_empresa_recibe_404_y_un_conductor_403()
    {
        var scenario = await ScenarioAsync();
        var incident = await ReportAsync(IncidentType.Delay, scenario.Route.Id);
        var request = new SendFamilyNoticeRequest(TrafficMessage, 20);

        var otherTenant = await factory.CreateClientFor(Guid.NewGuid()).PostAsJsonAsync(NoticeUrl(incident.Id), request);
        var driver = await factory.CreateClientFor(_tenantA, TestRoles.Driver).PostAsJsonAsync(NoticeUrl(incident.Id), request);

        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, driver.StatusCode);
        Assert.Equal(0L, await NoticeCountAsync(incident.Id));
    }

    /// <summary>Spec 028, CA-8: el aviso de retraso no lleva un enlace que ya caducó al acabar el curso.</summary>
    [Fact]
    public async Task CA8_spec028_el_aviso_de_retraso_no_lleva_un_enlace_caducado()
    {
        var scenario = await ScenarioAsync();
        await using (var connection = new NpgsqlConnection(factory.ConnectionString))
        {
            await connection.OpenAsync();
            await using var command = new NpgsqlCommand(
                "UPDATE routes.passenger_tracking_links SET \"ExpiresAt\" = now() - interval '1 day' WHERE \"TenantId\" = @tenant", connection);
            command.Parameters.AddWithValue("tenant", _tenantA);
            Assert.Equal(1, await command.ExecuteNonQueryAsync());
        }

        var incident = await ReportAsync(IncidentType.Delay, scenario.Route.Id);
        var response = await Office().PostAsJsonAsync(NoticeUrl(incident.Id), new SendFamilyNoticeRequest(TrafficMessage, 20));
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        var email = await WaitForEmailAsync(scenario.EmailWithLink, TimeSpan.FromSeconds(15));
        Assert.NotNull(email);
        var body = BodyOf(email!);
        Assert.Contains(TrafficMessage, body, StringComparison.Ordinal);
        Assert.DoesNotContain(scenario.Link.Url, body, StringComparison.Ordinal);
    }

    private HttpClient Office() => factory.CreateClientFor(_tenantA);

    private sealed record Scenario(RouteDto Route, TrackingLinkDto Link, string EmailWithLink, string EmailWithoutLink);

    /// <summary>Ruta con 3 pasajeros: 2 con correo de familia (uno con enlace de seguimiento) y 1 sin correo.</summary>
    private async Task<Scenario> ScenarioAsync()
    {
        var office = Office();
        var route = await CreateRouteAsync(office, $"Ruta Norte {Guid.NewGuid():N}"[..20]);
        var lucia = await AddPassengerAsync(office, route.Id, "Lucía Pérez", route.Stops[1].Id);
        var mario = await AddPassengerAsync(office, route.Id, "Mario Pérez", route.Stops[0].Id);
        await AddPassengerAsync(office, route.Id, "Sara Gómez", route.Stops[2].Id);

        var withLink = $"familia-{Guid.NewGuid():N}@example.com";
        var withoutLink = $"familia-{Guid.NewGuid():N}@example.com";
        await SetContactAsync(route.Id, lucia.Id, withLink, notifyBoarding: true);
        await SetContactAsync(route.Id, mario.Id, withoutLink, notifyBoarding: false);

        var link = await office.PostAsync($"/api/routes/{route.Id}/passengers/{lucia.Id}/tracking-link", null);
        link.EnsureSuccessStatusCode();
        return new Scenario(route, (await link.Content.ReadFromJsonAsync<TrackingLinkDto>())!, withLink, withoutLink);
    }

    private async Task SetContactAsync(Guid routeId, Guid passengerId, string email, bool notifyBoarding)
    {
        var response = await Office().PutAsJsonAsync(
            $"/api/routes/{routeId}/passengers/{passengerId}/family-contact", new SaveFamilyContactRequest(email, notifyBoarding));
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    private async Task<IncidentDto> ReportAsync(
        IncidentType type, Guid? routeId, Guid? vehicleId = null, string title = "Retraso en la ruta", string? description = null)
    {
        var response = await Office().PostAsJsonAsync("/api/incidents", new ReportIncidentRequest(type, title, description, vehicleId, routeId));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<IncidentDto>())!;
    }

    private async Task ChangeStatusAsync(Guid incidentId, IncidentStatus status, string? comment = null)
    {
        var response = await Office().PostAsJsonAsync($"/api/incidents/{incidentId}/status", new ChangeIncidentStatusRequest(status, comment));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<Guid> CreateVehicleAsync()
    {
        var plate = $"T{Guid.NewGuid():N}"[..10].ToUpperInvariant();
        var response = await Office().PostAsJsonAsync("/api/fleet/vehicles", new { plate, brand = "Irizar", model = "i6", seats = 55 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await response.Content.ReadFromJsonAsync<CreatedId>();
        return created!.Id;
    }

    private sealed record CreatedId(Guid Id);

    /// <summary>Sondea el enlace público hasta que cumpla la condición (el aviso llega por Outbox). Máx. ~15 peticiones.</summary>
    private async Task<PublicTrackingDto> WaitForPublicAsync(TrackingLinkDto link, Func<PublicTrackingDto, bool> condition)
    {
        PublicTrackingDto? last = null;
        for (var i = 0; i < 15; i++)
        {
            var response = await factory.CreateAnonymousClient().GetAsync($"/api/public/tracking/{link.Url["/seguimiento/".Length..]}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            last = (await response.Content.ReadFromJsonAsync<PublicTrackingDto>())!;
            if (condition(last))
            {
                return last;
            }

            await Task.Delay(700);
        }

        return last!;
    }

    private async Task<ReceivedEmail?> WaitForEmailAsync(string to, TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            var message = factory.Smtp.Messages.FirstOrDefault(m => m.To.Any(t => t.Contains(to, StringComparison.OrdinalIgnoreCase)));
            if (message is not null)
            {
                return message;
            }

            await Task.Delay(200);
        }

        return null;
    }

    /// <summary>Cuerpo del correo ya decodificado (SmtpClient envía en base64 el texto con tildes).</summary>
    private static string BodyOf(ReceivedEmail email)
    {
        var separator = email.Raw.IndexOf("\r\n\r\n", StringComparison.Ordinal);
        var headers = email.Raw[..separator];
        var body = email.Raw[(separator + 4)..];
        if (!headers.Contains("Content-Transfer-Encoding: base64", StringComparison.OrdinalIgnoreCase))
        {
            return body;
        }

        return Encoding.UTF8.GetString(Convert.FromBase64String(string.Concat(body.Where(c => !char.IsWhiteSpace(c)))));
    }

    private async Task CreateTenantAsync(Guid tenantId, string name)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "INSERT INTO tenants.tenants (\"Id\", \"Name\", \"TaxId\", \"CreatedAt\") VALUES (@id, @name, @taxId, now())", connection);
        command.Parameters.AddWithValue("id", tenantId);
        command.Parameters.AddWithValue("name", name);
        command.Parameters.AddWithValue("taxId", "B" + Random.Shared.Next(10_000_000, 99_999_999).ToString(System.Globalization.CultureInfo.InvariantCulture));
        await command.ExecuteNonQueryAsync();
    }

    private async Task<long> NoticeCountAsync(Guid incidentId)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "SELECT count(*) FROM incidents.incident_family_notices WHERE \"IncidentId\" = @id", connection);
        command.Parameters.AddWithValue("id", incidentId);
        return (long)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>Simula que los avisos de la incidencia se enviaron antes (el antirráfaga mira <c>SentAt</c>).</summary>
    private async Task MoveNoticesBackAsync(Guid incidentId, TimeSpan by)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE incidents.incident_family_notices SET \"SentAt\" = \"SentAt\" - @by WHERE \"IncidentId\" = @id", connection);
        command.Parameters.AddWithValue("by", by);
        command.Parameters.AddWithValue("id", incidentId);
        Assert.True(await command.ExecuteNonQueryAsync() > 0);
    }
}
