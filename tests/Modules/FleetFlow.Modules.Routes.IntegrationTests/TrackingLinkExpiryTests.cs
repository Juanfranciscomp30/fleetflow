using System.Net;
using System.Net.Http.Json;

using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Domain;

using Npgsql;

using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 028 (decisión sobre la 021) · El enlace de seguimiento caduca al final del curso (CA-6 y CA-7).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class TrackingLinkExpiryTests(RoutesApiFactory factory)
{
    private static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    private readonly Guid _tenantA = Guid.NewGuid();

    [Theory]
    [InlineData("2026-12-09", "2027-06-30")]
    [InlineData("2027-01-15", "2027-06-30")]
    [InlineData("2027-06-30", "2027-06-30")]
    [InlineData("2027-07-01", "2028-06-30")]
    [InlineData("2027-09-08", "2028-06-30")]
    public void CA6_el_curso_acaba_el_30_de_junio(string generatedOn, string expected)
    {
        Assert.Equal(DateOnly.Parse(expected, System.Globalization.CultureInfo.InvariantCulture),
            SchoolYear.EndOf(DateOnly.Parse(generatedOn, System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public async Task CA6_el_enlace_generado_dice_hasta_que_dia_del_curso_vale()
    {
        var (route, passenger) = await ScenarioAsync();

        var link = await GenerateAsync(route.Id, passenger.Id);

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Madrid).DateTime);
        Assert.Equal(SchoolYear.EndOf(today), link.ExpiresOn);
        Assert.Equal(6, link.ExpiresOn!.Value.Month);
        Assert.Equal(30, link.ExpiresOn!.Value.Day);
    }

    [Fact]
    public async Task CA7_un_enlace_del_curso_pasado_da_410_y_el_pasajero_queda_sin_enlace_hasta_generar_otro_distinto()
    {
        var (route, passenger) = await ScenarioAsync();
        var old = await GenerateAsync(route.Id, passenger.Id);
        await ExpireAsync(passenger.Id);

        var expired = await factory.CreateAnonymousClient().GetAsync($"/api/public/tracking/{TokenOf(old)}");

        Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);
        var listed = await Office().GetFromJsonAsync<List<PassengerDto>>($"/api/routes/{route.Id}/passengers");
        Assert.False(Assert.Single(listed!).HasTrackingLink);

        var renewed = await GenerateAsync(route.Id, passenger.Id);

        Assert.NotEqual(TokenOf(old), TokenOf(renewed));
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateAnonymousClient().GetAsync($"/api/public/tracking/{TokenOf(renewed)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateAnonymousClient().GetAsync($"/api/public/tracking/{TokenOf(old)}")).StatusCode);
    }

    private HttpClient Office() => factory.CreateClientFor(_tenantA);

    private static string TokenOf(TrackingLinkDto link) => link.Url["/seguimiento/".Length..];

    private async Task<(RouteDto Route, PassengerDto Passenger)> ScenarioAsync()
    {
        var route = await CreateRouteAsync(Office(), $"Curso {Guid.NewGuid():N}"[..20]);
        var passenger = await AddPassengerAsync(Office(), route.Id, "Lucía Pérez", route.Stops[1].Id);
        return (route, passenger);
    }

    private async Task<TrackingLinkDto> GenerateAsync(Guid routeId, Guid passengerId)
    {
        var response = await Office().PostAsync($"/api/routes/{routeId}/passengers/{passengerId}/tracking-link", null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TrackingLinkDto>())!;
    }

    /// <summary>Lleva el fin de curso del enlace activo al pasado (no hay reloj falso en la API).</summary>
    private async Task ExpireAsync(Guid passengerId)
    {
        await using var connection = new NpgsqlConnection(factory.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "UPDATE routes.passenger_tracking_links SET \"ExpiresAt\" = now() - interval '1 day' WHERE \"PassengerId\" = @id AND \"RevokedAt\" IS NULL",
            connection);
        command.Parameters.AddWithValue("id", passengerId);
        Assert.Equal(1, await command.ExecuteNonQueryAsync());
    }
}
