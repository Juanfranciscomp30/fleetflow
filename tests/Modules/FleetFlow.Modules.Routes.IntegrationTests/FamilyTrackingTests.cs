using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using Npgsql;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 021 · Enlace de seguimiento para familias (CA-1 a CA-11; CA-12 es del frontend).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class FamilyTrackingTests(RoutesApiFactory factory)
{
    // Ruta norte → sur por el mismo meridiano. El pasajero sube en Plaza.
    private static readonly SaveStopRequest Inicio = new("Inicio", 40.4500, -3.7074);
    private static readonly SaveStopRequest Parada = new("Plaza Mayor", 40.4155, -3.7074);
    private static readonly SaveStopRequest Destino = new("Colegio", 40.4000, -3.7074);

    // 1,5 km y 3 km al norte de Plaza (1° de latitud ≈ 111,2 km).
    private const double Near = 40.4155 + (1.5 / 111.2);
    private const double Far = 40.4155 + (3.0 / 111.2);

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _driverId = Guid.NewGuid();

    private static string LinkUrl(Guid routeId, Guid passengerId) => $"/api/routes/{routeId}/passengers/{passengerId}/tracking-link";

    private static string ContactUrl(Guid routeId, Guid passengerId) => $"/api/routes/{routeId}/passengers/{passengerId}/family-contact";

    private static string TokenOf(TrackingLinkDto link) => link.Url["/seguimiento/".Length..];

    [Fact]
    public async Task CA1_la_oficina_genera_el_enlace_y_en_bd_solo_se_guarda_el_hash()
    {
        var (route, passenger) = await ScenarioAsync();

        var response = await Office().PostAsync(LinkUrl(route.Id, passenger.Id), null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var link = (await response.Content.ReadFromJsonAsync<TrackingLinkDto>())!;
        Assert.StartsWith("/seguimiento/", link.Url, StringComparison.Ordinal);
        var token = TokenOf(link);
        Assert.Equal(43, token.Length);

        var stored = await ScalarAsync<string>(
            "SELECT \"TokenHash\" FROM routes.passenger_tracking_links WHERE \"PassengerId\" = @id AND \"RevokedAt\" IS NULL", passenger.Id);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token))), stored);
        Assert.NotEqual(token, stored);

        var listed = await Office().GetFromJsonAsync<List<PassengerDto>>($"/api/routes/{route.Id}/passengers");
        Assert.True(Assert.Single(listed!).HasTrackingLink);
    }

    [Fact]
    public async Task CA2_regenerar_o_revocar_invalida_el_enlace_anterior()
    {
        var (route, passenger) = await ScenarioAsync();
        var first = await GenerateAsync(route.Id, passenger.Id);

        var second = await GenerateAsync(route.Id, passenger.Id);

        Assert.Equal(HttpStatusCode.NotFound, (await Public().GetAsync(PublicUrl(first))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Public().GetAsync(PublicUrl(second))).StatusCode);

        var revoke = await Office().DeleteAsync(LinkUrl(route.Id, passenger.Id));

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Public().GetAsync(PublicUrl(second))).StatusCode);
    }

    [Fact]
    public async Task CA3_sin_viaje_en_curso_ve_ruta_y_parada_sin_posicion()
    {
        var (route, passenger) = await ScenarioAsync();
        var link = await GenerateAsync(route.Id, passenger.Id);

        var state = await PublicStateAsync(link);

        Assert.Equal((PublicTripStatuses.NoTrip, PassengerTripStates.Pending), (state.TripStatus, state.PassengerStatus));
        Assert.Equal(("Familias – mañana", "Plaza Mayor"), (state.RouteName, state.StopName));
        Assert.Null(state.Bus);
        Assert.Null(state.EtaMinutes);
    }

    [Fact]
    public async Task CA4_viaje_en_curso_con_el_bus_cerca_muestra_bus_y_hora_estimada()
    {
        var (route, passenger) = await ScenarioAsync();
        var link = await GenerateAsync(route.Id, passenger.Id);
        var trip = await StartTripAsync(route.Id);
        var at = DateTimeOffset.UtcNow.AddSeconds(-30);
        await SetPositionAsync(trip.Id, Near, -3.7074, at);

        var state = await PublicStateAsync(link);

        Assert.Equal(PublicTripStatuses.InProgress, state.TripStatus);
        Assert.NotNull(state.Bus);
        Assert.Equal(Near, state.Bus!.Latitude, 6);
        // 1,5 km a 25 km/h = 3,6 min → 4 min.
        Assert.Equal(4, state.EtaMinutes);
        Assert.NotNull(state.LastUpdateAt);
    }

    [Fact]
    public async Task CA5_con_el_bus_a_mas_de_2_km_hay_hora_estimada_pero_no_posicion()
    {
        var (route, passenger) = await ScenarioAsync();
        var link = await GenerateAsync(route.Id, passenger.Id);
        var trip = await StartTripAsync(route.Id);
        await SetPositionAsync(trip.Id, Far, -3.7074, DateTimeOffset.UtcNow.AddSeconds(-10));

        var response = await Public().GetAsync(PublicUrl(link));
        var json = await response.Content.ReadAsStringAsync();
        var state = (await response.Content.ReadFromJsonAsync<PublicTrackingDto>())!;

        Assert.Null(state.Bus);
        Assert.Equal(8, state.EtaMinutes);
        Assert.DoesNotContain(Far.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture), json, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CA6_con_posicion_de_hace_mas_de_2_minutos_no_hay_hora_estimada_ni_bus()
    {
        var (route, passenger) = await ScenarioAsync();
        var link = await GenerateAsync(route.Id, passenger.Id);
        var trip = await StartTripAsync(route.Id);
        var at = DateTimeOffset.UtcNow.AddMinutes(-3);
        await SetPositionAsync(trip.Id, Near, -3.7074, at);

        var state = await PublicStateAsync(link);

        Assert.Equal(PublicTripStatuses.InProgress, state.TripStatus);
        Assert.Null(state.EtaMinutes);
        Assert.Null(state.Bus);
        Assert.InRange((state.LastUpdateAt!.Value - at).Duration(), TimeSpan.Zero, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task CA7_la_familia_ve_la_subida_y_despues_la_bajada()
    {
        var (route, passenger) = await ScenarioAsync();
        var link = await GenerateAsync(route.Id, passenger.Id);
        var trip = await StartTripAsync(route.Id);

        await RecordAsync(trip.Id, passenger.Id, PassengerTripStates.Boarded);
        var boarded = await PublicStateAsync(link);

        Assert.Equal(PassengerTripStates.Boarded, boarded.PassengerStatus);
        Assert.NotNull(boarded.BoardedAt);
        Assert.Null(boarded.AlightedAt);

        await RecordAsync(trip.Id, passenger.Id, PassengerTripStates.Alighted);
        var alighted = await PublicStateAsync(link);

        Assert.Equal(PassengerTripStates.Alighted, alighted.PassengerStatus);
        Assert.NotNull(alighted.AlightedAt);
    }

    [Fact]
    public async Task CA8_con_aviso_activo_la_familia_recibe_un_correo_al_subir()
    {
        var (route, passenger) = await ScenarioAsync();
        var email = $"familia-{Guid.NewGuid():N}@example.com";
        var contact = await Office().PutAsJsonAsync(ContactUrl(route.Id, passenger.Id), new SaveFamilyContactRequest(email, true));
        Assert.Equal(HttpStatusCode.NoContent, contact.StatusCode);
        var trip = await StartTripAsync(route.Id);

        await RecordAsync(trip.Id, passenger.Id, PassengerTripStates.Boarded);

        var message = await WaitForEmailAsync(email, TimeSpan.FromSeconds(15));
        Assert.NotNull(message);
        // Con tildes, el asunto va codificado en base64 (=?utf-8?B?...?=): se compara ya codificado.
        var subject = Convert.ToBase64String(Encoding.UTF8.GetBytes("Lucía ha subido al autobús"));
        Assert.Contains(subject, message!.Raw, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CA8_sin_aviso_activo_no_se_envia_nada()
    {
        var (route, passenger) = await ScenarioAsync();
        var email = $"familia-{Guid.NewGuid():N}@example.com";
        await Office().PutAsJsonAsync(ContactUrl(route.Id, passenger.Id), new SaveFamilyContactRequest(email, false));
        var trip = await StartTripAsync(route.Id);

        await RecordAsync(trip.Id, passenger.Id, PassengerTripStates.Boarded);

        Assert.Null(await WaitForEmailAsync(email, TimeSpan.FromSeconds(3)));
    }

    [Fact]
    public async Task CA8_un_email_no_valido_da_400()
    {
        var (route, passenger) = await ScenarioAsync();

        var response = await Office().PutAsJsonAsync(ContactUrl(route.Id, passenger.Id), new SaveFamilyContactRequest("no-es-un-email", true));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CA9_la_respuesta_solo_lleva_el_nombre_de_pila_y_ningun_dato_ajeno()
    {
        var office = Office();
        var route = await CreateRouteAsync(office, "Familias – mañana", Inicio, Parada, Destino);
        await AssignAsync(office, route.Id, Guid.NewGuid(), _driverId);
        var lucia = await AddPassengerAsync(office, route.Id, "Lucía Pérez Gómez", route.Stops[1].Id);
        await AddPassengerAsync(office, route.Id, "Mario Ruiz", route.Stops[1].Id);
        var link = await GenerateAsync(route.Id, lucia.Id);

        var json = await (await Public().GetAsync(PublicUrl(link))).Content.ReadAsStringAsync();

        Assert.Contains("\"passengerFirstName\":\"Lucía\"", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Pérez", json, StringComparison.Ordinal);
        Assert.DoesNotContain("Mario", json, StringComparison.Ordinal);
        Assert.DoesNotContain(_driverId.ToString(), json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("vehicle", json, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("driver", json, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("no-existe-este-token-0000000000000000000000")]
    [InlineData("corto")]
    [InlineData("%2E%2E")]
    public async Task CA10_un_token_inexistente_o_mal_formado_da_404(string token)
    {
        var response = await Public().GetAsync($"/api/public/tracking/{token}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CA10_mas_de_30_peticiones_por_minuto_desde_la_misma_ip_dan_429()
    {
        var client = Public();
        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 31; i++)
        {
            statuses.Add((await client.GetAsync("/api/public/tracking/token-de-prueba")).StatusCode);
        }

        Assert.All(statuses.Take(30), s => Assert.Equal(HttpStatusCode.NotFound, s));
        Assert.Equal(HttpStatusCode.TooManyRequests, statuses[30]);
        // Otra IP no se ve afectada.
        Assert.Equal(HttpStatusCode.NotFound, (await Public().GetAsync("/api/public/tracking/token-de-prueba")).StatusCode);
    }

    [Fact]
    public async Task CA11_otra_empresa_recibe_404_y_un_conductor_403()
    {
        var (route, passenger) = await ScenarioAsync();

        var otherTenant = await factory.CreateClientFor(Guid.NewGuid()).PostAsync(LinkUrl(route.Id, passenger.Id), null);
        var driver = await factory.CreateClientFor(_tenantA, TestRoles.Driver, _driverId).PostAsync(LinkUrl(route.Id, passenger.Id), null);
        var otherContact = await factory.CreateClientFor(Guid.NewGuid())
            .PutAsJsonAsync(ContactUrl(route.Id, passenger.Id), new SaveFamilyContactRequest(null, false));

        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, driver.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherContact.StatusCode);
    }

    [Fact]
    public async Task CA4_si_el_pasajero_sube_en_la_primera_parada_tambien_tiene_hora_estimada()
    {
        var office = Office();
        var route = await CreateRouteAsync(office, "Familias – mañana", Parada, Destino);
        await AssignAsync(office, route.Id, Guid.NewGuid(), _driverId);
        var passenger = await AddPassengerAsync(office, route.Id, "Lucía Pérez", route.Stops[0].Id);
        var link = await GenerateAsync(route.Id, passenger.Id);
        var trip = await StartTripAsync(route.Id);
        await SetPositionAsync(trip.Id, Near, -3.7074, DateTimeOffset.UtcNow.AddSeconds(-10));

        var state = await PublicStateAsync(link);

        Assert.Equal(4, state.EtaMinutes);
        Assert.False(state.SignalLost);
    }

    [Fact]
    public async Task CA6_la_respuesta_indica_si_no_hay_senal()
    {
        var (route, passenger) = await ScenarioAsync();
        var link = await GenerateAsync(route.Id, passenger.Id);
        var trip = await StartTripAsync(route.Id);

        Assert.True((await PublicStateAsync(link)).SignalLost);

        await SetPositionAsync(trip.Id, Near, -3.7074, DateTimeOffset.UtcNow.AddMinutes(-3));
        Assert.True((await PublicStateAsync(link)).SignalLost);

        await SetPositionAsync(trip.Id, Near, -3.7074, DateTimeOffset.UtcNow);
        Assert.False((await PublicStateAsync(link)).SignalLost);
    }

    [Fact]
    public async Task CA10_el_enlace_funciona_aunque_el_navegador_tenga_sesion_de_otra_empresa()
    {
        var (route, passenger) = await ScenarioAsync();
        var link = await GenerateAsync(route.Id, passenger.Id);
        var otherCompany = factory.CreateClientFor(Guid.NewGuid());
        otherCompany.DefaultRequestHeaders.Add("X-Forwarded-For", "10.200.0.1");

        var response = await otherCompany.GetAsync(PublicUrl(link));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private HttpClient Office() => factory.CreateClientFor(_tenantA);

    /// <summary>Cliente anónimo con una IP propia (cabecera del proxy): el límite por IP no se cruza entre tests.</summary>
    private HttpClient Public()
    {
        var client = factory.CreateAnonymousClient();
        var bytes = Guid.NewGuid().ToByteArray();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"10.{bytes[0]}.{bytes[1]}.{bytes[2]}");
        return client;
    }

    private static string PublicUrl(TrackingLinkDto link) => $"/api/public/tracking/{TokenOf(link)}";

    private async Task<(RouteDto Route, PassengerDto Passenger)> ScenarioAsync()
    {
        var office = Office();
        var route = await CreateRouteAsync(office, "Familias – mañana", Inicio, Parada, Destino);
        await AssignAsync(office, route.Id, Guid.NewGuid(), _driverId);
        var passenger = await AddPassengerAsync(office, route.Id, "Lucía Pérez", route.Stops[1].Id);
        return (route, passenger);
    }

    private async Task<TrackingLinkDto> GenerateAsync(Guid routeId, Guid passengerId)
    {
        var response = await Office().PostAsync(LinkUrl(routeId, passengerId), null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TrackingLinkDto>())!;
    }

    private async Task<PublicTrackingDto> PublicStateAsync(TrackingLinkDto link)
    {
        var response = await Public().GetAsync(PublicUrl(link));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<PublicTrackingDto>())!;
    }

    private async Task<TripDto> StartTripAsync(Guid routeId)
    {
        var response = await Office().PostAsync($"/api/routes/{routeId}/trips", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TripDto>())!;
    }

    private async Task RecordAsync(Guid tripId, Guid passengerId, string kind)
    {
        var response = await Office().PostAsJsonAsync($"/api/routes/trips/{tripId}/boardings", new RecordBoardingRequest(passengerId, kind));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Fija la última posición del viaje con la hora que se quiera (la API solo acepta posiciones actuales).</summary>
    private async Task SetPositionAsync(Guid tripId, double latitude, double longitude, DateTimeOffset at)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE routes.trips SET \"LastLatitude\" = @lat, \"LastLongitude\" = @lon, \"LastPositionAt\" = @at, \"LastPositionSource\" = 'Device' WHERE \"Id\" = @id",
            connection);
        command.Parameters.AddWithValue("lat", latitude);
        command.Parameters.AddWithValue("lon", longitude);
        command.Parameters.AddWithValue("at", at);
        command.Parameters.AddWithValue("id", tripId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }

    private async Task<T?> ScalarAsync<T>(string sql, Guid id)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddWithValue("id", id);
        return (T?)await command.ExecuteScalarAsync();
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
}
