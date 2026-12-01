using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 020 · GPS del móvil del conductor (CA-10) y convivencia con el simulador (CA-12).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class DevicePositionTests(RoutesApiFactory factory)
{
    // Ruta Sur → Norte de ~1.000 m en el mismo meridiano.
    private static readonly SaveStopRequest South = new("Sur", 40.4000, -3.7000);
    private static readonly SaveStopRequest North = new("Norte", 40.4090, -3.7000);

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();
    private readonly Guid _driverId = Guid.NewGuid();

    private static string Url(Guid tripId) => $"/api/routes/trips/{tripId}/position";

    [Fact]
    public async Task CA10_el_conductor_envia_su_posicion_y_la_oficina_la_recibe_con_origen_Device()
    {
        var (trip, driver) = await StartTripAsync();
        await using var officeA = await ConnectAsync(_tenantA);
        await using var officeB = await ConnectAsync(_tenantB);
        var at = DateTimeOffset.UtcNow;

        var response = await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7000, 12, at));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var position = await officeA.WaitForAsync(trip.Id);
        Assert.Equal((40.4045, -3.7000, PositionSources.Device), (position.Latitude, position.Longitude, position.Source));
        Assert.Equal(("Norte", 1), (position.NextStopName, position.PassengersOnBoard));

        var active = await ActiveTripAsync(trip.Id);
        Assert.Equal((40.4045, -3.7000, PositionSources.Device), (active.Latitude!.Value, active.Longitude!.Value, active.PositionSource));
        Assert.InRange((active.PositionAt!.Value - at).Duration(), TimeSpan.Zero, TimeSpan.FromMilliseconds(1));

        await Task.Delay(500);
        Assert.DoesNotContain(officeB.Received, p => p.TripId == trip.Id);
    }

    [Theory]
    [InlineData(91, 0, 5)]
    [InlineData(-91, 0, 5)]
    [InlineData(40, 181, 5)]
    [InlineData(40, -181, 5)]
    [InlineData(40, -3.7, -1)]
    public async Task CA10_coordenadas_o_precision_fuera_de_rango_dan_400(double latitude, double longitude, double accuracy)
    {
        var (trip, driver) = await StartTripAsync();

        var response = await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(latitude, longitude, accuracy, DateTimeOffset.UtcNow));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null((await ActiveTripAsync(trip.Id)).Latitude);
    }

    [Fact]
    public async Task CA10_precision_peor_de_100_m_se_descarta_con_204()
    {
        var (trip, driver) = await StartTripAsync();

        var response = await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7, 150, DateTimeOffset.UtcNow));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Null((await ActiveTripAsync(trip.Id)).Latitude);
    }

    [Fact]
    public async Task CA10_una_posicion_anterior_a_la_ultima_se_descarta_con_204()
    {
        var (trip, driver) = await StartTripAsync();
        var now = DateTimeOffset.UtcNow;
        (await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7, 10, now))).EnsureSuccessStatusCode();

        var response = await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4010, -3.7, 10, now.AddSeconds(-20)));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(40.4045, (await ActiveTripAsync(trip.Id)).Latitude!.Value, 6);
    }

    [Fact]
    public async Task CA10_una_hora_mas_de_un_minuto_en_el_futuro_se_cambia_por_la_del_servidor()
    {
        var (trip, driver) = await StartTripAsync();

        (await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7, 10, DateTimeOffset.UtcNow.AddHours(2)))).EnsureSuccessStatusCode();

        var active = await ActiveTripAsync(trip.Id);
        Assert.InRange(active.PositionAt!.Value, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task CA10_otro_conductor_otra_empresa_o_viaje_terminado_dan_404_oficina_403_y_anonimo_401()
    {
        var (trip, driver) = await StartTripAsync();
        var body = new DevicePositionRequest(40.4045, -3.7, 10, DateTimeOffset.UtcNow);

        var otherDriver = await factory.CreateClientFor(_tenantA, TestRoles.Driver, Guid.NewGuid()).PostAsJsonAsync(Url(trip.Id), body);
        var otherTenant = await factory.CreateClientFor(_tenantB, TestRoles.Driver, _driverId).PostAsJsonAsync(Url(trip.Id), body);
        var office = await factory.CreateClientFor(_tenantA, TestRoles.Office).PostAsJsonAsync(Url(trip.Id), body);
        var admin = await factory.CreateClientFor(_tenantA, TestRoles.Admin).PostAsJsonAsync(Url(trip.Id), body);
        var anonymous = await factory.CreateAnonymousClient().PostAsJsonAsync(Url(trip.Id), body);

        Assert.Equal(HttpStatusCode.NotFound, otherDriver.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherTenant.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, office.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        (await driver.PostAsync($"/api/routes/trips/{trip.Id}/finish", null)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.NotFound, (await driver.PostAsJsonAsync(Url(trip.Id), body)).StatusCode);
    }

    [Fact]
    public async Task CA10_una_hora_mas_de_un_minuto_atrasada_se_cambia_por_la_del_servidor()
    {
        var (trip, driver) = await StartTripAsync();

        (await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7, 10, DateTimeOffset.UtcNow.AddHours(-2)))).EnsureSuccessStatusCode();

        var active = await ActiveTripAsync(trip.Id);
        Assert.Equal(PositionSources.Device, active.PositionSource);
        Assert.InRange(active.PositionAt!.Value, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
    }

    [Fact]
    public async Task CA12_el_movil_sustituye_a_la_posicion_simulada_aunque_su_reloj_vaya_unos_segundos_atras()
    {
        var (trip, driver) = await StartTripAsync();
        var now = DateTimeOffset.UtcNow;
        await TickAsync(now);

        (await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7, 10, now.AddSeconds(-5)))).EnsureSuccessStatusCode();

        var active = await ActiveTripAsync(trip.Id);
        Assert.Equal((40.4045, PositionSources.Device), (Math.Round(active.Latitude!.Value, 6), active.PositionSource));
    }

    [Fact]
    public async Task CA12_el_simulador_no_mueve_un_viaje_con_posicion_reciente_del_movil()
    {
        var (trip, driver) = await StartTripAsync();
        var at = DateTimeOffset.UtcNow;
        (await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7, 10, at))).EnsureSuccessStatusCode();

        await TickAsync(at.AddSeconds(30));

        var active = await ActiveTripAsync(trip.Id);
        Assert.Equal((40.4045, PositionSources.Device), (Math.Round(active.Latitude!.Value, 6), active.PositionSource));
    }

    [Fact]
    public async Task CA12_si_el_movil_deja_de_enviar_mas_de_60_s_el_simulador_lo_retoma()
    {
        var (trip, driver) = await StartTripAsync();
        var at = DateTimeOffset.UtcNow;
        (await driver.PostAsJsonAsync(Url(trip.Id), new DevicePositionRequest(40.4045, -3.7, 10, at))).EnsureSuccessStatusCode();

        await TickAsync(at.AddSeconds(61));

        var active = await ActiveTripAsync(trip.Id);
        Assert.Equal(PositionSources.Simulated, active.PositionSource);
        Assert.NotEqual(40.4045, Math.Round(active.Latitude!.Value, 6));
    }

    [Fact]
    public async Task CA12_los_viajes_sin_posiciones_del_movil_se_siguen_simulando()
    {
        var (trip, _) = await StartTripAsync();

        await TickAsync(trip.StartedAt.AddSeconds(10));

        var active = await ActiveTripAsync(trip.Id);
        Assert.NotNull(active.Latitude);
        Assert.Equal(PositionSources.Simulated, active.PositionSource);
    }

    private async Task<(TripDto Trip, HttpClient Driver)> StartTripAsync()
    {
        var office = factory.CreateClientFor(_tenantA);
        var route = await CreateRouteAsync(office, "Móvil", South, North);
        await AssignAsync(office, route.Id, Guid.NewGuid(), _driverId);
        var passenger = await AddPassengerAsync(office, route.Id, "Lucía", route.Stops[0].Id);
        var driver = factory.CreateClientFor(_tenantA, TestRoles.Driver, _driverId);
        var response = await driver.PostAsync($"/api/routes/{route.Id}/trips", null);
        response.EnsureSuccessStatusCode();
        var trip = (await response.Content.ReadFromJsonAsync<TripDto>())!;
        (await driver.PostAsJsonAsync($"/api/routes/trips/{trip.Id}/boardings",
            new RecordBoardingRequest(passenger.Id, PassengerTripStates.Boarded))).EnsureSuccessStatusCode();
        return (trip, driver);
    }

    private async Task TickAsync(DateTimeOffset now)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TripTrackingService>().TickAsync(now, CancellationToken.None);
    }

    private async Task<ActiveTripDto> ActiveTripAsync(Guid tripId)
    {
        var active = await factory.CreateClientFor(_tenantA).GetFromJsonAsync<List<ActiveTripDto>>("/api/routes/trips/active");
        return active!.Single(t => t.Id == tripId);
    }

    private async Task<Listener> ConnectAsync(Guid tenantId)
    {
        var userId = Guid.NewGuid().ToString();
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, TrackingHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.Headers[TestAuthHandler.RoleHeader] = TestRoles.Office;
                options.Headers[TestAuthHandler.UserHeader] = userId;
                options.Headers[TestAuthHandler.TenantHeader] = tenantId.ToString();
            })
            .Build();
        var listener = new Listener(connection);
        await connection.StartAsync();
        return listener;
    }

    /// <summary>Cliente SignalR que guarda los PositionUpdated recibidos.</summary>
    private sealed class Listener : IAsyncDisposable
    {
        private readonly HubConnection _connection;
        private readonly ConcurrentQueue<TripPositionDto> _received = new();

        public Listener(HubConnection connection)
        {
            _connection = connection;
            _connection.On<TripPositionDto>(TrackingHubContract.PositionUpdated, _received.Enqueue);
        }

        public IReadOnlyCollection<TripPositionDto> Received => _received.ToArray();

        public async Task<TripPositionDto> WaitForAsync(Guid tripId)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!timeout.IsCancellationRequested)
            {
                if (_received.LastOrDefault(p => p.TripId == tripId) is { } position)
                {
                    return position;
                }

                await Task.Delay(50);
            }

            throw new TimeoutException($"No llegó ninguna posición del viaje {tripId}.");
        }

        public ValueTask DisposeAsync() => _connection.DisposeAsync();
    }
}
