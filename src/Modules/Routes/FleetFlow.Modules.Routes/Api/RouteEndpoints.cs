using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Contracts.Routes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FleetFlow.Modules.Routes.Api;

/// <summary>Endpoints REST de rutas bajo /api/routes (spec 003).</summary>
internal static class RouteEndpoints
{
    public static void MapRouteEndpoints(this RouteGroupBuilder routes)
    {
        var group = routes.MapGroup(string.Empty)
            .RequireAuthorization(RoutesModule.ManageRoutesPolicy);

        group.MapGet("/", async (RouteService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct)));

        group.MapGet("/{id:guid}", async Task<Results<Ok<RouteDto>, NotFound>> (Guid id, RouteService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { Route: { } route } ? TypedResults.Ok(route) : TypedResults.NotFound());

        group.MapPost("/", async Task<IResult> (SaveRouteRequest request, RouteService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(request, ct);
            return result.Route is { } route
                ? TypedResults.Created($"/api/routes/{route.Id}", route)
                : ToError(result);
        });

        group.MapPut("/{id:guid}", async Task<IResult> (Guid id, SaveRouteRequest request, RouteService service, CancellationToken ct) =>
        {
            var result = await service.UpdateAsync(id, request, ct);
            return result.Route is { } route ? TypedResults.Ok(route) : ToError(result);
        });

        group.MapPut("/{id:guid}/assignment", async Task<IResult> (Guid id, AssignRouteRequest request, RouteService service, CancellationToken ct) =>
        {
            var result = await service.AssignAsync(id, request, ct);
            return result.Route is { } route ? TypedResults.Ok(route) : ToError(result);
        });

        group.MapDelete("/{id:guid}", async Task<IResult> (Guid id, RouteService service, CancellationToken ct) =>
        {
            var result = await service.DeleteAsync(id, ct);
            return result.Route is not null ? TypedResults.NoContent() : ToError(result);
        });
    }

    private static IResult ToError(RouteResult result) => result.Failure switch
    {
        RouteFailure.Invalid => TypedResults.ValidationProblem(result.Errors!),
        RouteFailure.NotFound => TypedResults.NotFound(),
        RouteFailure.DuplicateName => TypedResults.Problem(
            title: "Nombre de ruta repetido",
            detail: "Ya existe una ruta activa con ese nombre en la empresa.",
            statusCode: StatusCodes.Status409Conflict),
        RouteFailure.ConcurrentUpdate => TypedResults.Problem(
            title: "Ruta modificada a la vez",
            detail: "Otra persona ha cambiado esta ruta mientras la editabas. Vuelve a cargarla y repite el cambio.",
            statusCode: StatusCodes.Status409Conflict),
        RouteFailure.TripInProgress => TypedResults.Problem(
            title: "Ruta con un viaje en curso",
            detail: "No se puede dar de baja una ruta mientras tiene un viaje en curso: finalízalo antes.",
            statusCode: StatusCodes.Status409Conflict),
        RouteFailure.StopInUse => TypedResults.Problem(
            title: "Parada con pasajeros",
            detail: "No se puede quitar de la ruta una parada que tiene pasajeros: cámbialos antes de parada.",
            statusCode: StatusCodes.Status409Conflict),
        RouteFailure.NotEnoughWheelchairSpaces => TypedResults.Problem(
            title: "Sin plaza adaptada",
            detail: result.Detail,
            statusCode: StatusCodes.Status409Conflict),
        RouteFailure.ExpiredDocuments => TypedResults.Problem(
            title: ExpiredDocuments.Title,
            detail: result.Detail,
            statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Resultado sin error inesperado: {result.Failure}"),
    };
}
