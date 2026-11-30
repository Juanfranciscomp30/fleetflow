using System.Collections.Concurrent;
using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
using FleetFlow.Modules.Routes.Infrastructure.Tracking;
using static FleetFlow.Modules.Routes.IntegrationTests.RoutesTestData;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Spec 007 · GPS simulado y tiempo real por SignalR (CA-1 a CA-6).</summary>
[Collection(RoutesApiCollection.Name)]
public sealed class TrackingTests(RoutesApiFactory factory)
{
    // Dos paradas en el mismo meridiano separadas ~1.000 m: a 40 km/h se tarda ~90 s.
    private static readonly SaveStopRequest North = new("Norte", 40.4090, -3.7000);
    private static readonly SaveStopRequest South = new("Sur", 40.4000, -3.7000);
    private static readonly SaveStopRequest End = new("Fin", 40.4000, -3.6900);

    private readonly Guid _tenantA = Guid.NewGuid();
    private readonly Guid _tenantB = Guid.NewGuid();

    [Fact]
    public async Task CA1_al_iniciar_el_vehiculo_esta_en_la_primera_parada()
    {
        var trip = await StartTripAsync(_tenantA, South, North);
        await using var office = await ConnectAsync(_tenantA);

        await TickAsync(trip.StartedAt);

        var active = await ActiveTripAsync(_tenantA, trip.Id);
        Assert.Equal(40.4000, active.Latitude!.Value, 5);
        Assert.Equal(-3.7000, active.Longitude!.Value, 5);
        Assert.Equal("Norte", (await office.WaitForAsync(trip.Id)).NextStopName);
    }

    [Fact]
    public async Task CA2_avanza_por_las_paradas_y_se_detiene_en_la_ultima()
    {
        var trip = await StartTripAsync(_tenantA, South, North);
        await using var office = await ConnectAsync(_tenantA);

        var totalSeconds = 1000.8 / (40 / 3.6);
        await TickAsync(trip.StartedAt.AddSeconds(totalSeconds / 2));
        var half = await office.WaitForAsync(trip.Id);

        Assert.InRange(DistanceMeters(half.Latitude, half.Longitude, 40.4045, -3.7000), 0, 50);
        Assert.Equal("Norte", half.NextStopName);

        office.Clear();
        await TickAsync(trip.StartedAt.AddSeconds(totalSeconds * 3));
        var end = await office.WaitForAsync(trip.Id);

        Assert.Equal((40.4090, -3.7000), (Math.Round(end.Latitude, 5), Math.Round(end.Longitude, 5)));
        Assert.Null(end.NextStopName);
    }

    [Fact]
    public async Task CA2_con_tres_paradas_pasa_por_la_intermedia()
    {
        var trip = await StartTripAsync(_tenantA, North, South, End);

        // ~1.000 m hasta Sur y otros ~850 m hasta Fin: a los 1.100 m ya ha pasado Sur.
        await TickAsync(trip.StartedAt.AddSeconds(1100 / (40 / 3.6)));

        var active = await ActiveTripAsync(_tenantA, trip.Id);
        Assert.Equal(40.4000, active.Latitude!.Value, 4);
        Assert.True(active.Longitude > -3.7000, "Debe estar ya en el tramo Sur → Fin.");
    }

    [Fact]
    public async Task CA3_los_viajes_en_curso_incluyen_la_ultima_posicion()
    {
        var trip = await StartTripAsync(_tenantA, South, North);
        var before = await ActiveTripAsync(_tenantA, trip.Id);
        Assert.Null(before.Latitude);

        var now = trip.StartedAt.AddSeconds(10);
        await TickAsync(now);

        var after = await ActiveTripAsync(_tenantA, trip.Id);
        Assert.NotNull(after.Latitude);
        Assert.NotNull(after.Longitude);
        // PostgreSQL guarda microsegundos: se compara con 1 ms de margen.
        Assert.InRange((after.PositionAt!.Value - now).Duration(), TimeSpan.Zero, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task CA4_un_viaje_finalizado_no_se_mueve_ni_se_publica()
    {
        var trip = await StartTripAsync(_tenantA, South, North);
        var office = factory.CreateClientFor(_tenantA);
        (await office.PostAsync($"/api/routes/trips/{trip.Id}/finish", null)).EnsureSuccessStatusCode();
        await using var listener = await ConnectAsync(_tenantA);

        await TickAsync(trip.StartedAt.AddSeconds(30));

        await Task.Delay(500);
        Assert.Empty(listener.Received);
    }

    [Fact]
    public async Task CA5_cada_empresa_recibe_solo_las_posiciones_de_sus_viajes()
    {
        await using var officeA = await ConnectAsync(_tenantA);
        await using var officeB = await ConnectAsync(_tenantB);
        var trip = await StartTripAsync(_tenantA, South, North);
        var office = factory.CreateClientFor(_tenantA);
        var detail = await (await office.GetAsync($"/api/routes/trips/{trip.Id}")).Content.ReadFromJsonAsync<TripDto>();
        (await office.PostAsJsonAsync($"/api/routes/trips/{trip.Id}/boardings",
            new RecordBoardingRequest(detail!.Passengers[0].PassengerId, PassengerTripStates.Boarded))).EnsureSuccessStatusCode();

        await TickAsync(trip.StartedAt.AddSeconds(20));

        var position = await officeA.WaitForAsync(trip.Id);
        Assert.Equal((trip.Id, trip.RouteId, "Tracking", 1), (position.TripId, position.RouteId, position.RouteName, position.PassengersOnBoard));
        await Task.Delay(500);
        Assert.DoesNotContain(officeB.Received, p => p.TripId == trip.Id);
    }

    [Fact]
    public async Task CA6_sin_autenticar_conductor_o_sin_empresa_no_se_conectan_al_hub()
    {
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => ConnectAsync(tenantId: null, role: null));
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => ConnectAsync(_tenantA, TestRoles.Driver));
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => ConnectAsync(tenantId: null, TestRoles.Office));
    }

    [Theory]
    [InlineData("/hubs/tracking", "token-del-navegador")]
    [InlineData("/api/routes", null)]
    public async Task CA6_el_jwt_se_acepta_en_access_token_solo_para_el_hub(string path, string? expectedToken)
    {
        var options = factory.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get(JwtBearerDefaults.AuthenticationScheme);
        var http = new DefaultHttpContext();
        http.Request.Path = path;
        http.Request.QueryString = QueryString.Create("access_token", "token-del-navegador");
        var context = new MessageReceivedContext(
            http, new AuthenticationScheme(JwtBearerDefaults.AuthenticationScheme, null, typeof(JwtBearerHandler)), options);

        await options.Events.MessageReceived(context);

        Assert.Equal(expectedToken, context.Token);
    }

    [Fact]
    public async Task CA5_un_fallo_al_publicar_en_una_empresa_no_frena_a_las_demas()
    {
        await StartTripAsync(_tenantA, South, North);
        var tripB = await StartTripAsync(_tenantB, South, North);
        var publisher = new FailingPublisher(failFor: tenantId => tenantId != _tenantB);

        await using var scope = factory.Services.CreateAsyncScope();
        var tracking = ActivatorUtilities.CreateInstance<TripTrackingService>(scope.ServiceProvider, publisher);
        await tracking.TickAsync(tripB.StartedAt.AddSeconds(5), CancellationToken.None);

        Assert.Contains(publisher.Published, p => p.TripId == tripB.Id);
    }

    [Fact]
    public async Task CA5_un_fallo_al_publicar_un_viaje_no_frena_los_demas_de_la_empresa()
    {
        var first = await StartTripAsync(_tenantB, South, North);
        var second = await StartTripAsync(_tenantB, "Tracking vuelta", North, South);
        var publisher = new FailingPublisher(failFor: _ => false, failTrip: first.Id);

        await using var scope = factory.Services.CreateAsyncScope();
        var tracking = ActivatorUtilities.CreateInstance<TripTrackingService>(scope.ServiceProvider, publisher);
        await tracking.TickAsync(second.StartedAt.AddSeconds(5), CancellationToken.None);

        Assert.Contains(publisher.Published, p => p.TripId == second.Id);
    }

    [Fact]
    public async Task CA5_con_varias_instancias_solo_una_mueve_los_viajes()
    {
        var dataSource = factory.Services.GetRequiredService<NpgsqlDataSource>();
        await using var first = new TrackingLeaderLock(dataSource);
        await using var second = new TrackingLeaderLock(dataSource);

        Assert.True(await first.TryAcquireAsync(CancellationToken.None));
        Assert.True(await first.TryAcquireAsync(CancellationToken.None));
        Assert.False(await second.TryAcquireAsync(CancellationToken.None));

        await first.DisposeAsync();
        Assert.True(await second.TryAcquireAsync(CancellationToken.None));
    }

    private Task<TripDto> StartTripAsync(Guid tenantId, params SaveStopRequest[] stops) =>
        StartTripAsync(tenantId, "Tracking", stops);

    private async Task<TripDto> StartTripAsync(Guid tenantId, string routeName, params SaveStopRequest[] stops)
    {
        var office = factory.CreateClientFor(tenantId);
        var route = await CreateRouteAsync(office, routeName, stops);
        await AddPassengerAsync(office, route.Id, "Lucía", route.Stops[0].Id);
        var response = await office.PostAsync($"/api/routes/{route.Id}/trips", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TripDto>())!;
    }

    private async Task TickAsync(DateTimeOffset now)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<TripTrackingService>().TickAsync(now, CancellationToken.None);
    }

    private async Task<ActiveTripDto> ActiveTripAsync(Guid tenantId, Guid tripId)
    {
        var active = await factory.CreateClientFor(tenantId).GetFromJsonAsync<List<ActiveTripDto>>("/api/routes/trips/active");
        return active!.Single(t => t.Id == tripId);
    }

    private async Task<TrackingListener> ConnectAsync(Guid? tenantId, string? role = TestRoles.Office)
    {
        // El mismo usuario (sub) en todas las peticiones de la conexión: SignalR rechaza con 403 si cambia.
        var userId = Guid.NewGuid().ToString();
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, TrackingHubContract.Path), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                if (role is not null)
                {
                    options.Headers[TestAuthHandler.RoleHeader] = role;
                    options.Headers[TestAuthHandler.UserHeader] = userId;
                }

                if (tenantId is not null)
                {
                    options.Headers[TestAuthHandler.TenantHeader] = tenantId.Value.ToString();
                }
            })
            .Build();

        var listener = new TrackingListener(connection);
        await connection.StartAsync();
        return listener;
    }

    private static double DistanceMeters(double lat1, double lon1, double lat2, double lon2)
    {
        const double earthRadius = 6_371_000;
        var dLat = double.DegreesToRadians(lat2 - lat1);
        var dLon = double.DegreesToRadians(lon2 - lon1);
        var a = Math.Pow(Math.Sin(dLat / 2), 2)
            + (Math.Cos(double.DegreesToRadians(lat1)) * Math.Cos(double.DegreesToRadians(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2));
        return 2 * earthRadius * Math.Asin(Math.Sqrt(a));
    }

    /// <summary>Publicador que falla para las empresas indicadas y guarda lo que sí publica.</summary>
    private sealed class FailingPublisher(Func<Guid, bool> failFor, Guid? failTrip = null) : ITripPositionPublisher
    {
        public ConcurrentQueue<TripPositionDto> Published { get; } = new();

        public Task PublishAsync(Guid tenantId, TripPositionDto position, CancellationToken ct)
        {
            if (failFor(tenantId) || position.TripId == failTrip)
            {
                throw new InvalidOperationException("Redis caído (simulado).");
            }

            Published.Enqueue(position);
            return Task.CompletedTask;
        }
    }

    /// <summary>Cliente SignalR que guarda los PositionUpdated recibidos.</summary>
    private sealed class TrackingListener : IAsyncDisposable
    {
        private readonly HubConnection _connection;
        private readonly ConcurrentQueue<TripPositionDto> _received = new();

        public TrackingListener(HubConnection connection)
        {
            _connection = connection;
            _connection.On<TripPositionDto>(TrackingHubContract.PositionUpdated, _received.Enqueue);
        }

        public IReadOnlyCollection<TripPositionDto> Received => _received.ToArray();

        public void Clear() => _received.Clear();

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
