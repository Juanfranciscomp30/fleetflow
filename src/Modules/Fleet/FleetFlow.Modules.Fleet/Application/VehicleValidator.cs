using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using FleetFlow.Modules.Fleet.Domain;

namespace FleetFlow.Modules.Fleet.Application;

/// <summary>Validación manual de <see cref="SaveVehicleRequest"/>: un error por campo, con la clave del campo (Plate, Brand...).</summary>
internal static class VehicleValidator
{
    public const int MaxTextLength = 50;
    public const int MinSeats = 1;
    public const int MaxSeats = 90;
    public const int MaxWheelchairSpaces = 10;

    public static Dictionary<string, string[]> Validate(SaveVehicleRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Plate))
        {
            errors[nameof(request.Plate)] = ["La matrícula es obligatoria."];
        }
        else if (!Plate.IsValid(Plate.Normalize(request.Plate)))
        {
            errors[nameof(request.Plate)] = [$"La matrícula debe tener entre {Plate.MinLength} y {Plate.MaxLength} letras o dígitos."];
        }

        ValidateText(errors, nameof(request.Brand), request.Brand, "La marca");
        ValidateText(errors, nameof(request.Model), request.Model, "El modelo");

        if (request.Seats is < MinSeats or > MaxSeats)
        {
            errors[nameof(request.Seats)] = [$"Las plazas deben estar entre {MinSeats} y {MaxSeats}."];
        }

        if (request.WheelchairSpaces is < 0 or > MaxWheelchairSpaces)
        {
            errors[nameof(request.WheelchairSpaces)] = [$"Las plazas para silla de ruedas deben estar entre 0 y {MaxWheelchairSpaces}."];
        }

        return errors;
    }

    private static void ValidateText(Dictionary<string, string[]> errors, string field, string? value, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = [$"{label} es obligatori{(label.StartsWith("La", StringComparison.Ordinal) ? "a" : "o")}."];
        }
        else if (value.Trim().Length > MaxTextLength)
        {
            errors[field] = [$"{label} admite como máximo {MaxTextLength} caracteres."];
        }
    }
}
