using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Profile;
using FleetFlow.Modules.Billing.Contracts.Quotes;
using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Tracking;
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

    private const string DriverEmail = "conductor@autocaresdemo.es";

    private static readonly (string Email, string FullName, string Role)[] Users =
    [
        ("oficina@autocaresdemo.es", "Luis Gómez", Roles.Office),
        (DriverEmail, "Marta Ruiz", Roles.Driver),
    ];

    private static readonly SaveVehicleRequest[] Vehicles =
    [
        new("1234KLM", "Mercedes-Benz", "Tourismo", 55, WheelchairSpaces: 2),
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

    /// <summary>Pasajeros que necesitan plaza de silla de ruedas (spec 026).</summary>
    private static readonly HashSet<string> WheelchairPassengers = ["Hugo Ferrer"];

    /// <summary>Pasajera de la ruta escolar cuya familia recibe el enlace de seguimiento (spec 021).</summary>
    private const string TrackedPassenger = "Lucía Navarro";

    /// <summary>
    /// Documentos con caducidad (spec 022): matrícula (null = la conductora), tipo, referencia y días hasta que caduca,
    /// contados desde el día en que se ejecuta el cargador, para que el semáforo salga en sus tres colores.
    /// </summary>
    private static readonly (string? Plate, ComplianceDocumentType Type, string Reference, int DaysLeft)[] Documents =
    [
        ("1234KLM", ComplianceDocumentType.Itv, "ITV-2026-118", 45),
        ("1234KLM", ComplianceDocumentType.Insurance, "Póliza 55-4410", 200),
        ("5678LMN", ComplianceDocumentType.Itv, "ITV-2026-342", 150),
        ("5678LMN", ComplianceDocumentType.Tachograph, "TAC-7781", 25),
        ("3456NPR", ComplianceDocumentType.Insurance, "Póliza 55-9921", -3),
        ("3456NPR", ComplianceDocumentType.Itv, "ITV-2026-207", 9),
        ("9012MNP", ComplianceDocumentType.Itv, "ITV-2026-415", 300),
        (null, ComplianceDocumentType.DrivingLicence, "Carnet D", 400),
        (null, ComplianceDocumentType.Cap, "CAP 2021", 20),
    ];

    /// <summary>
    /// Spec 028: un autocar con un documento caducado no puede salir ni asignarse. Los documentos de los autocares de las
    /// rutas de demo que caduquen antes de estos días se renuevan al relanzar el cargador, para que la demo no se bloquee.
    /// </summary>
    private const int RenewRouteDocumentsWithinDays = 14;

    /// <summary>Presupuestos (spec 024): cliente, origen, destino, pasajeros, líneas y hasta qué estado se llevan.</summary>
    private static readonly (string Customer, string Origin, string Destination, int Passengers, QuoteLineRequest[] Lines, QuoteStatus Status)[] Quotes =
    [
        ("Colegio San José", "Valencia", "Albufera (excursión escolar)", 45,
            [new("Autocar 55 plazas, media jornada", 1, 320m)], QuoteStatus.Draft),
        ("Polígono Las Torres", "Aeropuerto de Manises", "Hotel Las Arenas", 30,
            [new("Traslado aeropuerto - hotel", 2, 180m)], QuoteStatus.Sent),
        ("Colegio San José", "Valencia", "Parque Warner (Madrid)", 52,
            [new("Autocar 55 plazas, ida y vuelta", 1, 980m), new("Peajes y aparcamiento", 1, 85m), new("Dietas del conductor", 1, 40m)],
            QuoteStatus.Accepted),
    ];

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
        // Antes de asignar rutas e iniciar el viaje: con un documento caducado la API los bloquea (spec 028).
        await EnsureDocumentsAsync(vehicleIds, cancellationToken);
        var routeIds = await EnsureRoutesAsync(vehicleIds, cancellationToken);
        await EnsurePassengersAsync(routeIds, cancellationToken);
        await EnsureActiveTripAsync(routeIds[TripRouteName], cancellationToken);
        await EnsureBillingAsync(cancellationToken);
        await EnsureQuotesAsync(cancellationToken);
        var trackingUrl = await EnsureTrackingLinkAsync(routeIds[TripRouteName], cancellationToken);
        return new DemoSeedResult(trackingUrl);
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
        var existing = await GetAsync<List<VehicleDto>>("/api/fleet/vehicles", ct);
        var byPlate = existing.ToDictionary(v => v.Plate, v => v.Id, StringComparer.OrdinalIgnoreCase);

        // Autocares de una ejecución anterior a la spec 026: se les ponen sus plazas de silla de ruedas, solo si siguen
        // a 0, para no deshacer lo que la oficina haya cambiado en la demo.
        foreach (var current in existing.Where(v => v.WheelchairSpaces == 0))
        {
            var wanted = Vehicles.FirstOrDefault(v => string.Equals(v.Plate, current.Plate, StringComparison.OrdinalIgnoreCase));
            if (wanted is { WheelchairSpaces: > 0 })
            {
                var updated = await http.PutAsJsonAsync($"/api/fleet/vehicles/{current.Id}",
                    new SaveVehicleRequest(current.Plate, current.Brand, current.Model, current.Seats, wanted.WheelchairSpaces), ct);
                await EnsureSuccessAsync(updated, $"poner las plazas de silla de ruedas a {current.Plate}", ct);
            }
        }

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
        var driverId = (await GetAsync<List<UserResponse>>("/api/users", ct)).Single(u => u.Email.Equals(DriverEmail, StringComparison.OrdinalIgnoreCase)).Id;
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
            // Puede haber nombres repetidos si la oficina los añadió en la demo: vale el primero.
            var existing = (await GetAsync<List<PassengerDto>>($"/api/routes/{routeId}/passengers", ct))
                .GroupBy(p => p.FullName).ToDictionary(g => g.Key, g => g.First());

            for (var i = 0; i < stops.Length; i++)
            {
                var stopId = route.Stops.Single(s => s.Order == i + 1).Id;
                foreach (var name in stops[i])
                {
                    var needsWheelchair = WheelchairPassengers.Contains(name);
                    if (!existing.TryGetValue(name, out var passenger))
                    {
                        var response = await http.PostAsJsonAsync($"/api/routes/{routeId}/passengers", new SavePassengerRequest(name, stopId, needsWheelchair), ct);
                        await EnsureSuccessAsync(response, $"dar de alta a {name} en {routeName}", ct);
                    }
                    else if (needsWheelchair && !passenger.NeedsWheelchairSpace)
                    {
                        // Pasajero de una ejecución anterior a la spec 026. Nunca se desmarca a nadie.
                        var response = await http.PutAsJsonAsync($"/api/routes/{routeId}/passengers/{passenger.Id}",
                            new SavePassengerRequest(name, passenger.StopId, needsWheelchair), ct);
                        await EnsureSuccessAsync(response, $"marcar la silla de ruedas de {name}", ct);
                    }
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

    private async Task EnsureDocumentsAsync(Dictionary<string, Guid> vehicleIds, CancellationToken ct)
    {
        var driverId = (await GetAsync<List<UserResponse>>("/api/users", ct)).Single(u => u.Email.Equals(DriverEmail, StringComparison.OrdinalIgnoreCase)).Id;
        var existing = (await GetAsync<List<ComplianceDocumentDto>>("/api/fleet/documents", ct))
            .GroupBy(d => (d.Type, d.VehicleId, d.DriverUserId)).ToDictionary(g => g.Key, g => g.First());
        var routePlates = DemoRoutes.Select(r => r.Plate).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var today = TodayInMadrid();

        foreach (var document in Documents)
        {
            Guid? vehicleId = document.Plate is null ? null : vehicleIds[document.Plate];
            Guid? driverUserId = document.Plate is null ? driverId : null;
            var request = new SaveComplianceDocumentRequest(document.Type, vehicleId, driverUserId, document.Reference, today.AddDays(document.DaysLeft));
            if (existing.TryGetValue((document.Type, vehicleId, driverUserId), out var current))
            {
                // Los autocares de las rutas no pueden quedarse con papeles caducados (spec 028): se renuevan como en la demo.
                if (document.Plate is not null && routePlates.Contains(document.Plate) && current.DaysLeft < RenewRouteDocumentsWithinDays)
                {
                    var renewed = await http.PutAsJsonAsync($"/api/fleet/documents/{current.Id}", request, ct);
                    await EnsureSuccessAsync(renewed, $"renovar el documento {document.Reference}", ct);
                }

                continue;
            }

            var response = await http.PostAsJsonAsync("/api/fleet/documents", request, ct);
            await EnsureSuccessAsync(response, $"crear el documento {document.Reference}", ct);
        }
    }

    private async Task EnsureQuotesAsync(CancellationToken ct)
    {
        var customers = (await GetAsync<List<CustomerDto>>("/api/billing/customers", ct)).ToDictionary(c => c.Name, c => c.Id);
        var existing = (await GetAsync<List<QuoteDto>>("/api/billing/quotes", ct))
            .GroupBy(q => q.Destination).ToDictionary(g => g.Key, g => g.First());
        var serviceDate = TodayInMadrid().AddDays(20);

        foreach (var quote in Quotes)
        {
            if (!existing.TryGetValue(quote.Destination, out var current))
            {
                var request = new SaveQuoteRequest(customers[quote.Customer], serviceDate, quote.Origin, quote.Destination, quote.Passengers, quote.Lines);
                var response = await http.PostAsJsonAsync("/api/billing/quotes", request, ct);
                await EnsureSuccessAsync(response, $"crear el presupuesto a {quote.Destination}", ct);
                current = (await response.Content.ReadFromJsonAsync<QuoteDto>(ct))!;
            }

            // Si una ejecución anterior se cortó a medias, se completan los pasos que falten (borrador → enviado → aceptado).
            if (quote.Status is QuoteStatus.Sent or QuoteStatus.Accepted && current.Status == QuoteStatus.Draft)
            {
                var sent = await http.PostAsync($"/api/billing/quotes/{current.Id}/send", content: null, ct);
                await EnsureSuccessAsync(sent, $"enviar el presupuesto a {quote.Destination}", ct);
                current = current with { Status = QuoteStatus.Sent };
            }

            if (quote.Status == QuoteStatus.Accepted && current.Status == QuoteStatus.Sent)
            {
                var accepted = await http.PostAsJsonAsync($"/api/billing/quotes/{current.Id}/status", new ChangeQuoteStatusRequest(QuoteStatus.Accepted), ct);
                await EnsureSuccessAsync(accepted, $"aceptar el presupuesto a {quote.Destination}", ct);
            }
        }
    }

    /// <summary>
    /// Crea el enlace de la familia si no tiene uno activo y devuelve su URL. Si ya lo tiene no se toca, para no romper un
    /// enlace ya compartido; su URL no se puede volver a mostrar porque la API solo guarda el hash.
    /// </summary>
    private async Task<string?> EnsureTrackingLinkAsync(Guid routeId, CancellationToken ct)
    {
        var passengers = (await GetAsync<List<PassengerDto>>($"/api/routes/{routeId}/passengers", ct)).Where(p => p.FullName == TrackedPassenger).ToList();
        var passenger = passengers.FirstOrDefault();
        if (passenger is null || passengers.Any(p => p.HasTrackingLink))
        {
            return null;
        }

        var response = await http.PostAsync($"/api/routes/{routeId}/passengers/{passenger.Id}/tracking-link", content: null, ct);
        await EnsureSuccessAsync(response, $"crear el enlace de seguimiento de {TrackedPassenger}", ct);
        return (await response.Content.ReadFromJsonAsync<TrackingLinkDto>(ct))!.Url;
    }

    /// <summary>Fecha de hoy en Madrid, la misma con la que la API calcula el semáforo de caducidades (UTC si no hay datos de zonas horarias).</summary>
    private static DateOnly TodayInMadrid()
    {
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            zone = TimeZoneInfo.Utc;
        }

        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, zone).DateTime);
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
