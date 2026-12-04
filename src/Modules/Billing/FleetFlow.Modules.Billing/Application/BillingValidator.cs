using System.Net.Mail;

using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Profile;
using FleetFlow.Modules.Billing.Contracts.Quotes;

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
    public const int MaxPlaceLength = 200;
    public const int MaxQuoteLines = 20;
    public const int MaxQuotePassengers = 90;
    public const decimal MaxQuantity = 10_000m;
    public const decimal MaxVatRate = 21m;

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

    /// <summary>Presupuesto (spec 024, CA-2). <paramref name="today"/> es la fecha de Madrid.</summary>
    public static Dictionary<string, string[]> Validate(SaveQuoteRequest request, DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();
        if (request.CustomerId is null || request.CustomerId == Guid.Empty)
        {
            errors[nameof(request.CustomerId)] = ["El cliente es obligatorio."];
        }

        if (request.ServiceDate is null)
        {
            errors[nameof(request.ServiceDate)] = ["La fecha del servicio es obligatoria."];
        }

        Required(errors, nameof(request.Origin), request.Origin, MaxPlaceLength, "El origen");
        Required(errors, nameof(request.Destination), request.Destination, MaxPlaceLength, "El destino");
        if (request.Passengers is < 1 or > MaxQuotePassengers)
        {
            errors[nameof(request.Passengers)] = [$"Los pasajeros deben estar entre 1 y {MaxQuotePassengers}."];
        }

        var lines = request.Lines ?? [];
        if (lines.Count == 0)
        {
            errors[nameof(request.Lines)] = ["El presupuesto necesita al menos una línea."];
        }
        else if (lines.Count > MaxQuoteLines)
        {
            errors[nameof(request.Lines)] = [$"Un presupuesto admite como máximo {MaxQuoteLines} líneas."];
        }

        for (var i = 0; i < lines.Count; i++)
        {
            var prefix = $"{nameof(request.Lines)}[{i}]";
            var line = lines[i];
            if (line is null)
            {
                errors[prefix] = ["La línea está vacía."];
                continue;
            }

            Required(errors, $"{prefix}.{nameof(line.Concept)}", line.Concept, MaxNameLength, "El concepto");
            if (line.Quantity <= 0 || line.Quantity > MaxQuantity)
            {
                errors[$"{prefix}.{nameof(line.Quantity)}"] = [$"La cantidad debe ser mayor que 0 y como mucho {MaxQuantity:0}."];
            }
            else if (decimal.Round(line.Quantity, 2) != line.Quantity)
            {
                errors[$"{prefix}.{nameof(line.Quantity)}"] = ["La cantidad admite como máximo 2 decimales."];
            }

            Amount(errors, $"{prefix}.{nameof(line.UnitPrice)}", line.UnitPrice, "El precio unitario");
            if (!errors.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal)) && line.Quantity * line.UnitPrice > MaxAmount)
            {
                // Mantiene base y total dentro de las columnas numeric(12,2) (20 líneas × 1 M€ + IVA).
                errors[prefix] = [$"El importe de la línea no puede superar {MaxAmount:0} €."];
            }
        }

        if (request.VatRate is { } vat && (vat < 0 || vat > MaxVatRate || decimal.Round(vat, 2) != vat))
        {
            errors[nameof(request.VatRate)] = [$"El IVA debe estar entre 0 y {MaxVatRate:0} %."];
        }

        if (request.ValidUntil is { } validUntil && validUntil < today)
        {
            errors[nameof(request.ValidUntil)] = ["La validez no puede ser anterior a hoy."];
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
