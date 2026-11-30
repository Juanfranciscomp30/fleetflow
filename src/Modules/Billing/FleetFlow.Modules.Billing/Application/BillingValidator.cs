using System.Net.Mail;

using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Profile;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>Validación manual de las peticiones de Billing: un error por campo, con la clave del campo.</summary>
internal static class BillingValidator
{
    public const int MaxNameLength = 200;
    public const int MaxTaxIdLength = 20;
    public const int MaxAddressLength = 300;
    public const int MaxEmailLength = 254;
    public const int MaxTariffs = 20;
    public const int MaxPassengers = 1000;
    public const decimal MaxAmount = 1_000_000m;

    public static Dictionary<string, string[]> Validate(SaveBillingProfileRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        Required(errors, nameof(request.LegalName), request.LegalName, MaxNameLength, "La razón social");
        Required(errors, nameof(request.TaxId), request.TaxId, MaxTaxIdLength, "El CIF");
        Required(errors, nameof(request.Address), request.Address, MaxAddressLength, "La dirección");
        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            Email(errors, nameof(request.Email), request.Email);
        }

        return errors;
    }

    public static Dictionary<string, string[]> Validate(SaveCustomerRequest request)
    {
        var errors = new Dictionary<string, string[]>();
        Required(errors, nameof(request.Name), request.Name, MaxNameLength, "El nombre");
        Optional(errors, nameof(request.TaxId), request.TaxId, MaxTaxIdLength, "El CIF");
        Optional(errors, nameof(request.Address), request.Address, MaxAddressLength, "La dirección");
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            errors[nameof(request.Email)] = ["El email es obligatorio: ahí se envían las facturas."];
        }
        else
        {
            Email(errors, nameof(request.Email), request.Email);
        }

        var tariffs = request.Tariffs ?? [];
        if (tariffs.Count > MaxTariffs)
        {
            errors[nameof(request.Tariffs)] = [$"Un cliente admite como máximo {MaxTariffs} tarifas."];
        }

        for (var i = 0; i < tariffs.Count; i++)
        {
            ValidateTariff(errors, $"{nameof(request.Tariffs)}[{i}]", tariffs[i]);
        }

        return errors;
    }

    private static void ValidateTariff(Dictionary<string, string[]> errors, string prefix, TariffDto? tariff)
    {
        if (tariff is null)
        {
            errors[prefix] = ["La tarifa está vacía."];
            return;
        }

        var before = errors.Count;
        Required(errors, $"{prefix}.{nameof(tariff.Description)}", tariff.Description, MaxNameLength, "La descripción");
        Amount(errors, $"{prefix}.{nameof(tariff.MonthlyFee)}", tariff.MonthlyFee, "La cuota mensual");
        Amount(errors, $"{prefix}.{nameof(tariff.PricePerPassenger)}", tariff.PricePerPassenger, "El precio por pasajero");

        if (tariff.Passengers is < 0 or > MaxPassengers)
        {
            errors[$"{prefix}.{nameof(tariff.Passengers)}"] = [$"Los pasajeros deben estar entre 0 y {MaxPassengers}."];
        }

        if (errors.Count == before && tariff.MonthlyFee == 0 && (tariff.PricePerPassenger == 0 || tariff.Passengers == 0))
        {
            errors[prefix] = ["La tarifa debe tener cuota mensual o precio por pasajero con pasajeros."];
        }
    }

    /// <summary>Importes en euros: no negativos, con 2 decimales como mucho y acotados (las columnas son numeric(12,2)).</summary>
    private static void Amount(Dictionary<string, string[]> errors, string field, decimal value, string label)
    {
        if (value < 0)
        {
            errors[field] = [$"{label} no puede ser negativ{(label.StartsWith("La", StringComparison.Ordinal) ? "a" : "o")}."];
        }
        else if (value > MaxAmount)
        {
            errors[field] = [$"{label} no puede superar {MaxAmount:0} €."];
        }
        else if (decimal.Round(value, 2) != value)
        {
            errors[field] = [$"{label} admite como máximo 2 decimales."];
        }
    }

    private static void Required(Dictionary<string, string[]> errors, string field, string? value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            errors[field] = [$"{label} es obligatori{(label.StartsWith("La", StringComparison.Ordinal) ? "a" : "o")}."];
        }
        else
        {
            Optional(errors, field, value, maxLength, label);
        }
    }

    private static void Optional(Dictionary<string, string[]> errors, string field, string? value, int maxLength, string label)
    {
        if (value is not null && value.Trim().Length > maxLength)
        {
            errors[field] = [$"{label} admite como máximo {maxLength} caracteres."];
        }
    }

    private static void Email(Dictionary<string, string[]> errors, string field, string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length > MaxEmailLength
            || !MailAddress.TryCreate(trimmed, out var address)
            || address.Address != trimmed
            || !address.Host.Contains('.', StringComparison.Ordinal))
        {
            errors[field] = ["El email no es válido."];
        }
    }
}
