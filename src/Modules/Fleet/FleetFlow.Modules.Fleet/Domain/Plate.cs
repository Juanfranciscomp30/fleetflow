using System.Text.RegularExpressions;

namespace FleetFlow.Modules.Fleet.Domain;

/// <summary>Reglas de la matrícula: se guarda en mayúsculas, sin espacios ni guiones, y solo letras y dígitos.</summary>
public static partial class Plate
{
    public const int MinLength = 4;
    public const int MaxLength = 15;

    /// <summary><c>"1234-abc"</c> → <c>"1234ABC"</c>.</summary>
    public static string Normalize(string plate) =>
        plate.Trim().Replace(" ", string.Empty, StringComparison.Ordinal).Replace("-", string.Empty, StringComparison.Ordinal).ToUpperInvariant();

    public static bool IsValid(string normalizedPlate) => ValidPlate().IsMatch(normalizedPlate);

    [GeneratedRegex("^[A-Z0-9]{4,15}$")]
    private static partial Regex ValidPlate();
}
