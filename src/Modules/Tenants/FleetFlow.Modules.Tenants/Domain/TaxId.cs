using System.Text.RegularExpressions;

namespace FleetFlow.Modules.Tenants.Domain;

/// <summary>
/// CIF de una empresa española: letra del tipo de entidad, 7 dígitos y un carácter de control (dígito o letra A-J).
/// Solo se valida el formato; el dígito de control no se comprueba en el MVP.
/// </summary>
public static partial class TaxId
{
    public static bool IsValid(string? value) => value is not null && Pattern().IsMatch(Normalize(value));

    /// <summary>Forma canónica con la que se guarda: sin espacios y en mayúsculas.</summary>
    public static string Normalize(string value) => value.Trim().ToUpperInvariant();

    [GeneratedRegex("^[ABCDEFGHJNPQRSUVW][0-9]{7}[0-9A-J]$")]
    private static partial Regex Pattern();
}
