namespace FleetFlow.Modules.Billing.Application;

internal enum BillingFailure
{
    None,
    Invalid,
    NotFound,
    Conflict,
}

/// <summary>Resultado de un caso de uso de Billing. Los endpoints lo traducen a códigos HTTP.</summary>
internal sealed record BillingResult<T>(BillingFailure Failure, T? Value = default, Dictionary<string, string[]>? Errors = null, string? Detail = null)
{
    public static BillingResult<T> Ok(T value) => new(BillingFailure.None, value);

    public static BillingResult<T> Invalid(Dictionary<string, string[]> errors) => new(BillingFailure.Invalid, Errors: errors);

    public static BillingResult<T> Invalid(string field, string message) => Invalid(new Dictionary<string, string[]> { [field] = [message] });

    public static BillingResult<T> NotFound() => new(BillingFailure.NotFound);

    public static BillingResult<T> Conflict(string detail) => new(BillingFailure.Conflict, Detail: detail);
}
