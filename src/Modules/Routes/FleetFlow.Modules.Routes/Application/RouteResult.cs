using FleetFlow.Modules.Routes.Contracts.Routes;

namespace FleetFlow.Modules.Routes.Application;

internal enum RouteFailure
{
    None,
    Invalid,
    NotFound,
    DuplicateName,
    ConcurrentUpdate,
    StopInUse,
    TripInProgress,

    /// <summary>El vehículo no tiene plazas de silla suficientes para los pasajeros que las necesitan (spec 026).</summary>
    NotEnoughWheelchairSpaces,

    /// <summary>El vehículo tiene algún documento caducado y no puede trabajar (spec 028).</summary>
    ExpiredDocuments,
}

/// <summary>Resultado de un caso de uso de rutas. Los endpoints lo traducen a códigos HTTP.</summary>
internal sealed record RouteResult(RouteFailure Failure, RouteDto? Route = null, Dictionary<string, string[]>? Errors = null, string? Detail = null)
{
    public static RouteResult Ok(RouteDto route) => new(RouteFailure.None, route);

    public static RouteResult Invalid(Dictionary<string, string[]> errors) => new(RouteFailure.Invalid, Errors: errors);

    public static readonly RouteResult NotFound = new(RouteFailure.NotFound);

    public static readonly RouteResult DuplicateName = new(RouteFailure.DuplicateName);

    public static readonly RouteResult ConcurrentUpdate = new(RouteFailure.ConcurrentUpdate);

    public static readonly RouteResult StopInUse = new(RouteFailure.StopInUse);

    public static readonly RouteResult TripInProgress = new(RouteFailure.TripInProgress);

    public static RouteResult NotEnoughWheelchairSpaces(int available, int needed) => new(
        RouteFailure.NotEnoughWheelchairSpaces,
        Detail: $"El vehículo tiene {available} {(available == 1 ? "plaza adaptada" : "plazas adaptadas")} y la ruta necesita {needed}");

    public static RouteResult ExpiredDocuments(string detail) => new(RouteFailure.ExpiredDocuments, Detail: detail);
}
