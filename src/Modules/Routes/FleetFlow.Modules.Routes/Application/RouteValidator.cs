using FleetFlow.Modules.Routes.Contracts.Routes;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>Reglas de la spec 003. Devuelve un error por campo, con claves tipo <c>Stops[1].Latitude</c>.</summary>
internal static class RouteValidator
{
    public const int MaxNameLength = 100;
    public const int MinStops = 2;
    public const int MaxStops = 50;

    public static Dictionary<string, string[]> Validate(SaveRouteRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["Name"] = ["El nombre es obligatorio."];
        }
        else if (request.Name.Trim().Length > MaxNameLength)
        {
            errors["Name"] = [$"El nombre admite como máximo {MaxNameLength} caracteres."];
        }

        if (request.Stops is null || request.Stops.Count < MinStops || request.Stops.Count > MaxStops)
        {
            errors["Stops"] = [$"La ruta necesita entre {MinStops} y {MaxStops} paradas."];
            if (request.Stops is null || request.Stops.Count > MaxStops)
            {
                // Con demasiadas paradas no se validan una a una: la respuesta sería enorme.
                return errors;
            }
        }

        for (var i = 0; i < (request.Stops?.Count ?? 0); i++)
        {
            var stop = request.Stops![i];
            if (stop is null)
            {
                errors[$"Stops[{i}]"] = ["La parada no puede ser nula."];
                continue;
            }

            if (string.IsNullOrWhiteSpace(stop.Name) || stop.Name.Trim().Length > MaxNameLength)
            {
                errors[$"Stops[{i}].Name"] = [$"El nombre de la parada es obligatorio (máx. {MaxNameLength})."];
            }

            if (stop.Latitude is not { } latitude || latitude is < -90 or > 90 || double.IsNaN(latitude))
            {
                errors[$"Stops[{i}].Latitude"] = ["La latitud es obligatoria y debe estar entre -90 y 90."];
            }

            if (stop.Longitude is not { } longitude || longitude is < -180 or > 180 || double.IsNaN(longitude))
            {
                errors[$"Stops[{i}].Longitude"] = ["La longitud es obligatoria y debe estar entre -180 y 180."];
            }
        }

        return errors;
    }
}
