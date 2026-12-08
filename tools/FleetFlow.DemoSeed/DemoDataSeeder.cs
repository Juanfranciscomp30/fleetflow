using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Profile;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Tenants.Contracts;

namespace FleetFlow.DemoSeed;

/// <summary>
/// Crea (o completa) la empresa de demo a través de la API pública (spec 011).
/// Es idempotente: busca cada dato por su clave natural (email, matrícula, título, nombre) antes de crearlo.
/// </summary>
public sealed class DemoDataSeeder(HttpClient http, string password)
{
    public const string AdminEmail = "admin@autocaresdemo.es";
    public const string CompanyName = "Autocares Demo S.L.";
    private const string CompanyTaxId = "B12345674";

    private static readonly (string Email, string FullName, string Role)[] Users =
    [
        ("oficina@autocaresdemo.es", "Luis Gómez", Roles.Office),
        ("conductor@autocaresdemo.es", "Marta Ruiz", Roles.Driver),
    ];

    private static readonly SaveVehicleRequest[] Vehicles =
    [
        new("1234KLM", "Mercedes-Benz", "Tourismo", 55),
        new("5678LMN", "Irizar", "i6", 59),
        new("9012MNP", "Setra", "S 515 HD", 50),
        new("3456NPR", "Iveco", "Crossway", 39),
    ];

    private static readonly (string Plate, IncidentType Type, string Title, string Description, IncidentStatus[] Path)[] Incidents =
    [
        ("1234KLM", IncidentType.Breakdown, "Avería del aire acondicionado",
            "El climatizador no enfría desde la parada de la Av. del Puerto.", []),
        ("5678LMN", IncidentType.Delay, "Retraso de 20 minutos por obras en la V-21",
            "Desvío por obras; avisadas las familias de la ruta de la mañana.", [IncidentStatus.InProgress]),
        ("9012MNP", IncidentType.Passenger, "Mochila olvidada en el autocar",
            "Un alumno de 3.º B dejó la mochila en la fila 6; entregada en secretaría.", [IncidentStatus.InProgress, IncidentStatus.Resolved]),
    ];

    private static readonly (string Name, string Plate, bool WithDriver, SaveStopRequest[] Stops)[] DemoRoutes =
    [
        ("Colegio San José – mañana", "1234KLM", true,
        [
            new("Plaza del Ayuntamiento", 39.4699, -0.3763, new TimeOnly(7, 45)),
            new("Av. del Puerto – Ayora", 39.4646, -0.3442, new TimeOnly(7, 55)),
            new("Benimaclet", 39.4862, -0.3605, new TimeOnly(8, 10)),
            new("Colegio San José", 39.4780, -0.3990, new TimeOnly(8, 30)),
        ]),
        ("Polígono Las Torres – turno de mañana", "5678LMN", false,
        [
            new("Estación de Burjassot", 39.5097, -0.4131, new TimeOnly(6, 30)),
            new("Paterna centro", 39.5027, -0.4406, new TimeOnly(6, 45)),
            new("Polígono Las Torres", 39.5150, -0.4560, new TimeOnly(7, 0)),
        ]),
    ];

    /// <summary>Pasajeros por ruta: cada fila es una parada (por orden) con sus pasajeros.</summary>
    private static readonly Dictionary<string, string[][]> DemoPassengers = new()
    {
        ["Colegio San José – mañana"] =
        [
            ["Lucía Navarro", "Hugo Ferrer", "Martina Soler"],
            ["Pablo Ibáñez", "Sofía Castillo", "Mateo Llorens"],
            ["Valeria Moreno", "Daniel Pons", "Carla Vidal"],
        ],
        ["Polígono Las Torres – turno de mañana"] =
        [
            ["José Antonio Ruiz", "Rosa Belda"],
            ["Francisco Gil", "Inmaculada Sanz"],
        ],
    };

    private const string TripRouteName = "Colegio San José – mañana";

    private static readonly SaveBillingProfileRequest Profile =
        new(CompanyName, CompanyTaxId, "Av. del Puerto 12, 46024 Valencia", "facturacion@autocaresdemo.es");

    private static readonly SaveCustomerRequest[] Customers =
    [
        new("Colegio San José", "R4600001A", "administracion@colegiosanjose.example.com", "C/ Mayor 5, 46001 Valencia",
            [new TariffDto("Ruta escolar mañana y tarde", null, 1850m, 0m, 0)]),
        new("Polígono Las Torres", "B98765432", "rrhh@poligonolastorres.example.com", "C/ Industria 40, 46980 Paterna",
            [new TariffDto("Transporte de trabajadores, turno de mañana", null, 1200m, 15m, 40)]),
    ];

    public async Task<DemoSeedResult> SeedAsync(CancellationToken cancellationToken = default)
    {
        await EnsureCompanyAsync(cancellationToken);
        await LoginAsync(cancellationToken);
        await EnsureUsersAsync(cancellationToken);
        var vehicleIds = await EnsureVehiclesAsync(cancellationToken);
        await EnsureIncidentsAsync(vehicleIds, cancellationToken);
        var routeIds = await EnsureRoutesAsync(vehicleIds, cancellationToken);
        await EnsurePassengersAsync(routeIds, cancellationToken);
        await EnsureActiveTripAsync(routeIds[TripRouteName], cancellationToken);
        await EnsureBillingAsync(cancellationToken);
        return new DemoSeedResult(null);
    }

    private async Task EnsureCompanyAsync(CancellationToken ct)
    {
        var response = await http.PostAsJsonAsync("/api/tenants", new
        {
            companyName = CompanyName,
            taxId = CompanyTaxId,
            adminEmail = AdminEmail,
            adminPassword = password,
            adminFullName = "Ana Martín",
        }, ct);

        // 409: la empresa (o su admin) ya existe de una ejecución anterior.
        if (response.StatusCode != HttpStatusCode.Conflict)
        {
            await EnsureSuccessAsync(response, "registrar la empresa", ct);
        }
    }

    private async Task LoginAsync(CancellationToken ct)
    {
        var response = await http.PostAsJsonAsync("/api/auth/login", new { email = AdminEmail, password }, ct);
        await EnsureSuccessAsync(response, "iniciar sesión como admin de demo", ct);
        var login = await response.Content.ReadFromJsonAsync<LoginResponse>(ct);
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.AccessToken);
    }

    private async Task EnsureUsersAsync(CancellationToken ct)
    {
        var existing = (await GetAsync<List<UserResponse>>("/api/users", ct)).Select(u => u.Email).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (email, fullName, role) in Users.Where(u => !existing.Contains(u.Email)))
        {
            var response = await http.PostAsJsonAsync("/api/users", new { email, password, fullName, role }, ct);
            await EnsureSuccessAsync(response, $"crear el usuario {email}", ct);
        }
    }

    private async Task<Dictionary<string, Guid>> EnsureVehiclesAsync(CancellationToken ct)
    {
        var byPlate = (await GetAsync<List<VehicleDto>>("/api/fleet/vehicles", ct)).ToDictionary(v => v.Plate, v => v.Id, StringComparer.OrdinalIgnoreCase);
        foreach (var vehicle in Vehicles.Where(v => !byPlate.ContainsKey(v.Plate!)))
        {
            var response = await http.PostAsJsonAsync("/api/fleet/vehicles", vehicle, ct);
            await EnsureSuccessAsync(response, $"crear el autocar {vehicle.Plate}", ct);
            var created = await response.Content.ReadFromJsonAsync<VehicleDto>(ct);
            byPlate[vehicle.Plate!] = created!.Id;
        }

        return byPlate;
    }

    private async Task EnsureIncidentsAsync(Dictionary<string, Guid> vehicleIds, CancellationToken ct)
    {
        var existing = (await GetAsync<List<IncidentSummaryDto>>("/api/incidents", ct)).Select(i => i.Title).ToHashSet();
        foreach (var incident in Incidents.Where(i => !existing.Contains(i.Title)))
        {
            var request = new ReportIncidentRequest(incident.Type, incident.Title, incident.Description, vehicleIds[incident.Plate], null);
            var response = await http.PostAsJsonAsync("/api/incidents", request, ct);
            await EnsureSuccessAsync(response, $"crear la incidencia \"{incident.Title}\"", ct);
            var created = await response.Content.ReadFromJsonAsync<IncidentDto>(ct);

            foreach (var status in incident.Path)
            {
                var change = await http.PostAsJsonAsync($"/api/incidents/{created!.Id}/status", new ChangeIncidentStatusRequest(status, "Datos de demo"), ct);
                await EnsureSuccessAsync(change, $"pasar \"{incident.Title}\" a {status}", ct);
            }
        }
    }

    private async Task<Dictionary<string, Guid>> EnsureRoutesAsync(Dictionary<string, Guid> vehicleIds, CancellationToken ct)
    {
        var driverId = (await GetAsync<List<UserResponse>>("/api/users", ct)).Single(u => u.Role == Roles.Driver).Id;
        var byName = (await GetAsync<List<RouteSummaryDto>>("/api/routes", ct)).ToDictionary(r => r.Name, r => r.Id);

        foreach (var route in DemoRoutes)
        {
            if (!byName.TryGetValue(route.Name, out var routeId))
            {
                var response = await http.PostAsJsonAsync("/api/routes", new SaveRouteRequest(route.Name, route.Stops), ct);
                await EnsureSuccessAsync(response, $"crear la ruta {route.Name}", ct);
                routeId = (await response.Content.ReadFromJsonAsync<RouteDto>(ct))!.Id;
                byName[route.Name] = routeId;
            }

            // La asignación se reaplica siempre: es idempotente y deja la ruta como en la spec aunque alguien la cambiara.
            var assignment = new AssignRouteRequest(vehicleIds[route.Plate], route.WithDriver ? driverId : null);
            var assigned = await http.PutAsJsonAsync($"/api/routes/{routeId}/assignment", assignment, ct);
            await EnsureSuccessAsync(assigned, $"asignar autocar y conductor a {route.Name}", ct);
        }

        return byName;
    }

    private async Task EnsurePassengersAsync(Dictionary<string, Guid> routeIds, CancellationToken ct)
    {
        foreach (var (routeName, stops) in DemoPassengers)
        {
            var routeId = routeIds[routeName];
            var route = await GetAsync<RouteDto>($"/api/routes/{routeId}", ct);
            var existing = (await GetAsync<List<PassengerDto>>($"/api/routes/{routeId}/passengers", ct)).Select(p => p.FullName).ToHashSet();

            for (var i = 0; i < stops.Length; i++)
            {
                var stopId = route.Stops.Single(s => s.Order == i + 1).Id;
                foreach (var name in stops[i].Where(n => !existing.Contains(n)))
                {
                    var response = await http.PostAsJsonAsync($"/api/routes/{routeId}/passengers", new SavePassengerRequest(name, stopId), ct);
                    await EnsureSuccessAsync(response, $"dar de alta a {name} en {routeName}", ct);
                }
            }
        }
    }

    private async Task EnsureActiveTripAsync(Guid routeId, CancellationToken ct)
    {
        var active = await GetAsync<List<ActiveTripDto>>("/api/routes/trips/active", ct);
        if (active.Any(t => t.RouteId == routeId))
        {
            return;
        }

        var started = await http.PostAsync($"/api/routes/{routeId}/trips", content: null, ct);
        await EnsureSuccessAsync(started, $"iniciar un viaje de {TripRouteName}", ct);
        var trip = (await started.Content.ReadFromJsonAsync<TripDto>(ct))!;

        // Suben los pasajeros de la primera parada: el viaje se ve "en marcha" en el panel.
        foreach (var passenger in trip.Passengers.Where(p => p.StopOrder == 1))
        {
            var boarding = await http.PostAsJsonAsync($"/api/routes/trips/{trip.Id}/boardings",
                new RecordBoardingRequest(passenger.PassengerId, PassengerTripStates.Boarded), ct);
            await EnsureSuccessAsync(boarding, $"registrar la subida de {passenger.FullName}", ct);
        }
    }

    private async Task EnsureBillingAsync(CancellationToken ct)
    {
        var profile = await http.PutAsJsonAsync("/api/billing/profile", Profile, ct);
        await EnsureSuccessAsync(profile, "guardar el perfil de facturación", ct);

        var existing = (await GetAsync<List<CustomerDto>>("/api/billing/customers", ct)).Select(c => c.Name).ToHashSet();
        foreach (var customer in Customers.Where(c => !existing.Contains(c.Name!)))
        {
            var response = await http.PostAsJsonAsync("/api/billing/customers", customer, ct);
            await EnsureSuccessAsync(response, $"crear el cliente {customer.Name}", ct);
        }
    }

    private async Task<T> GetAsync<T>(string url, CancellationToken ct)
    {
        var response = await http.GetAsync(url, ct);
        await EnsureSuccessAsync(response, $"leer {url}", ct);
        return (await response.Content.ReadFromJsonAsync<T>(ct))!;
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, string action, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"No se pudo {action}: {(int)response.StatusCode} {body}");
        }
    }

    private sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAt);

    private sealed record UserResponse(Guid Id, string Email, string FullName, string Role);
}

/// <summary>Resultado del cargador. <paramref name="FamilyTrackingUrl"/>: URL relativa del enlace de familia creado en esta ejecución, o null si ya existía.</summary>
public sealed record DemoSeedResult(string? FamilyTrackingUrl);
