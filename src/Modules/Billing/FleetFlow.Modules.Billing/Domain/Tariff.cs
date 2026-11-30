namespace FleetFlow.Modules.Billing.Domain;

/// <summary>Tarifa contratada por un cliente (spec 004, S-1). Se guarda como tipo propiedad del cliente.</summary>
internal sealed record Tariff(string Description, Guid? RouteId, decimal MonthlyFee, decimal PricePerPassenger, int Passengers);
