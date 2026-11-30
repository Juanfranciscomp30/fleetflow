namespace FleetFlow.Modules.Billing.Contracts.Profile;

/// <summary>Datos fiscales de la empresa que emite las facturas (spec 004).</summary>
public sealed record BillingProfileDto(string LegalName, string TaxId, string Address, string? Email);

/// <summary>Petición para crear o actualizar el perfil de facturación. Campos anulables para validar en servidor.</summary>
public sealed record SaveBillingProfileRequest(string? LegalName, string? TaxId, string? Address, string? Email);
