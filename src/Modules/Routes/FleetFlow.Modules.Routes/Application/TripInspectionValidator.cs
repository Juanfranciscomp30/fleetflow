using FleetFlow.Modules.Routes.Contracts.Trips;
using FleetFlow.Modules.Routes.Domain;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>Valida la revisión de salida (spec 023): los 8 puntos una sola vez y nota (máx. 200) en cada fallo.</summary>
internal static class TripInspectionValidator
{
    private const string ItemsField = "Inspection.Items";

    /// <summary>Errores por campo; vacío si es válida. <paramref name="items"/> sale con los puntos normalizados (nota recortada).</summary>
    public static Dictionary<string, string[]> Validate(TripInspectionRequest? inspection, out List<TripInspectionItem> items)
    {
        items = [];
        var errors = new Dictionary<string, string[]>();
        if (inspection?.Items is not { } requested)
        {
            errors["Inspection"] = ["La revisión de salida es obligatoria para iniciar el viaje."];
            return errors;
        }

        var known = InspectionItems.All.Select(i => i.Key).ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < requested.Count; index++)
        {
            var item = requested[index];
            var field = $"{ItemsField}[{index}]";
            if (item is null || item.Key is null || !known.Contains(item.Key))
            {
                errors[$"{field}.Key"] = ["Punto de revisión desconocido."];
                continue;
            }

            if (!seen.Add(item.Key))
            {
                errors[$"{field}.Key"] = ["Este punto está repetido."];
                continue;
            }

            var note = string.IsNullOrWhiteSpace(item.Note) ? null : item.Note.Trim();
            if (!item.Ok && note is null)
            {
                errors[$"{field}.Note"] = ["Explica el fallo en la nota."];
            }
            else if (!item.Ok && note is { Length: > InspectionItems.MaxNoteLength })
            {
                errors[$"{field}.Note"] = [$"La nota no puede superar {InspectionItems.MaxNoteLength} caracteres."];
            }

            items.Add(new TripInspectionItem(item.Key, item.Ok, item.Ok ? null : note));
        }

        if (errors.Count == 0 && seen.Count != known.Count)
        {
            errors[ItemsField] = [$"La revisión debe incluir los {known.Count} puntos."];
        }

        // Se guardan en el orden de la lista, sea cual sea el orden en que lleguen.
        var order = InspectionItems.All.Select((i, n) => (i.Key, n)).ToDictionary(x => x.Key, x => x.n);
        items = [.. items.OrderBy(i => order[i.Key])];
        return errors;
    }
}
