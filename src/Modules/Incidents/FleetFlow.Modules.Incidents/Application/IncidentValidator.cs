using FleetFlow.Modules.Incidents.Contracts;
using FleetFlow.Modules.Incidents.Domain;

namespace FleetFlow.Modules.Incidents.Application;

/// <summary>Validación manual de las peticiones: un error por campo, con la clave del campo (Type, Title...).</summary>
internal static class IncidentValidator
{
    public static Dictionary<string, string[]> Validate(ReportIncidentRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Type is not { } type || !Enum.IsDefined(type))
        {
            errors[nameof(request.Type)] = ["El tipo es obligatorio: Breakdown, Delay, Accident o Passenger."];
        }

        if (string.IsNullOrWhiteSpace(request.Title))
        {
            errors[nameof(request.Title)] = ["El título es obligatorio."];
        }
        else if (request.Title.Trim().Length > Incident.MaxTitleLength)
        {
            errors[nameof(request.Title)] = [$"El título admite como máximo {Incident.MaxTitleLength} caracteres."];
        }

        if (request.Description is { } description && description.Trim().Length > Incident.MaxDescriptionLength)
        {
            errors[nameof(request.Description)] = [$"La descripción admite como máximo {Incident.MaxDescriptionLength} caracteres."];
        }

        if (IsMissing(request.VehicleId) && IsMissing(request.RouteId))
        {
            errors[nameof(request.VehicleId)] = ["Indica el vehículo, la ruta o ambos."];
        }

        return errors;
    }

    private static bool IsMissing(Guid? id) => id is null || id == Guid.Empty;

    public static Dictionary<string, string[]> Validate(ChangeIncidentStatusRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.Status is not { } status || !Enum.IsDefined(status))
        {
            errors[nameof(request.Status)] = ["El estado es obligatorio: Open, InProgress, Resolved o Closed."];
        }

        if (request.Comment is { } comment && comment.Trim().Length > Incident.MaxCommentLength)
        {
            errors[nameof(request.Comment)] = [$"El comentario admite como máximo {Incident.MaxCommentLength} caracteres."];
        }

        return errors;
    }
}
