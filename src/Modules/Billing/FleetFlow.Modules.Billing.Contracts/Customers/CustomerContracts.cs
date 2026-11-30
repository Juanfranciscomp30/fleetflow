namespace FleetFlow.Modules.Billing.Contracts.Customers;

/// <summary>
/// Tarifa contratada por un cliente: cuota mensual fija y, opcionalmente, precio por pasajero × pasajeros (spec 004, S-1).
/// </summary>
public sealed record TariffDto(string Description, Guid? RouteId, decimal MonthlyFee, decimal PricePerPassenger, int Passengers);

/// <summary>Cliente al que factura la empresa (colegio, empresa, ayuntamiento...).</summary>
public sealed record CustomerDto(Guid Id, string Name, string? TaxId, string Email, string? Address, IReadOnlyList<TariffDto> Tariffs);

/// <summary>Alta o edición completa de un cliente. Al editar, las tarifas se reemplazan.</summary>
public sealed record SaveCustomerRequest(string? Name, string? TaxId, string? Email, string? Address, IReadOnlyList<TariffDto>? Tariffs);
