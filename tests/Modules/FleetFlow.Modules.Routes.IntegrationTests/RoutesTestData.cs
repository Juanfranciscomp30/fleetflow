using System.Net.Http.Json;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Routes;
using FleetFlow.Modules.Routes.Contracts.Trips;

namespace FleetFlow.Modules.Routes.IntegrationTests;

/// <summary>Datos y atajos compartidos por los tests de Routes.</summary>
internal static class RoutesTestData
{
    public static readonly SaveStopRequest Plaza = new("Plaza Mayor", 40.4155, -3.7074, new TimeOnly(7, 45));
    public static readonly SaveStopRequest Estacion = new("Estación", 40.4065, -3.6895, new TimeOnly(7, 55));
    public static readonly SaveStopRequest Colegio = new("Colegio San José", 40.4300, -3.6800, new TimeOnly(8, 10));

    public static async Task<RouteDto> CreateRouteAsync(HttpClient office, string name, params SaveStopRequest[] stops)
    {
        if (stops.Length == 0)
        {
            stops = [Plaza, Estacion, Colegio];
        }

        var response = await office.PostAsJsonAsync("/api/routes", new SaveRouteRequest(name, stops));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RouteDto>())!;
    }

    public static async Task<RouteDto> AssignAsync(HttpClient office, Guid routeId, Guid? vehicleId, Guid? driverId)
    {
        var response = await office.PutAsJsonAsync($"/api/routes/{routeId}/assignment", new AssignRouteRequest(vehicleId, driverId));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RouteDto>())!;
    }

    public static async Task<PassengerDto> AddPassengerAsync(HttpClient office, Guid routeId, string fullName, Guid stopId)
    {
        var response = await office.PostAsJsonAsync($"/api/routes/{routeId}/passengers", new SavePassengerRequest(fullName, stopId));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PassengerDto>())!;
    }

    /// <summary>Cuerpo para iniciar un viaje con la revisión de salida (spec 023) con los 8 puntos en OK.</summary>
    public static StartTripRequest AllOk() =>
        new(new TripInspectionRequest(InspectionItems.All.Select(i => new InspectionItemRequest(i.Key, true)).ToList()));

    /// <summary>Revisión con los 8 puntos en OK salvo los indicados, que van con fallo y su nota.</summary>
    public static StartTripRequest WithFailures(params (string Key, string? Note)[] failures) =>
        new(new TripInspectionRequest(InspectionItems.All
            .Select(i => failures.FirstOrDefault(f => f.Key == i.Key) is { Key: not null } f
                ? new InspectionItemRequest(i.Key, false, f.Note)
                : new InspectionItemRequest(i.Key, true))
            .ToList()));

    /// <summary>Inicia un viaje como conductor: con la revisión de salida en OK (spec 023).</summary>
    public static Task<HttpResponseMessage> DriverStartAsync(HttpClient driver, Guid routeId) =>
        driver.PostAsJsonAsync($"/api/routes/{routeId}/trips", AllOk());
}
