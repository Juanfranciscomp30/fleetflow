namespace FleetFlow.Modules.Routes.Application;

internal enum ServiceFailure
{
    None,
    Invalid,
    NotFound,
    Conflict,
}

/// <summary>Resultado de un caso de uso de pasajeros o viajes. Los endpoints lo traducen a códigos HTTP.</summary>
internal sealed record ServiceResult<T>(
    ServiceFailure Failure, T? Value = default, Dictionary<string, string[]>? Errors = null, string? Detail = null, string? Title = null)
    where T : class
{
    public static ServiceResult<T> Ok(T value) => new(ServiceFailure.None, value);

    public static ServiceResult<T> Invalid(string field, string message) => new(ServiceFailure.Invalid, Errors: new() { [field] = [message] });

    public static ServiceResult<T> Invalid(Dictionary<string, string[]> errors) => new(ServiceFailure.Invalid, Errors: errors);

    public static ServiceResult<T> NotFound() => new(ServiceFailure.NotFound);

    public static ServiceResult<T> Conflict(string detail, string? title = null) => new(ServiceFailure.Conflict, Detail: detail, Title: title);
}
