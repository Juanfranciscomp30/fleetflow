using System.Text.Json;
using FleetFlow.Modules.Routes.Application;
using FleetFlow.Modules.Routes.Contracts.Passengers;
using FleetFlow.Modules.Routes.Contracts.Tracking;
using FleetFlow.Modules.Routes.Contracts.Trips;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FleetFlow.Modules.Routes.Api;

/// <summary>Endpoints de pasajeros y viajes bajo /api/routes (spec 006).</summary>
internal static class TripEndpoints
{
    public static void MapPassengerEndpoints(this RouteGroupBuilder routes)
    {
        var group = routes.MapGroup("/{routeId:guid}/passengers")
            .RequireAuthorization(RoutesModule.ManageRoutesPolicy);

        group.MapGet("/", async (Guid routeId, PassengerService service, CancellationToken ct) =>
            ToHttp(await service.ListAsync(routeId, ct), TypedResults.Ok));

        group.MapPost("/", async (Guid routeId, SavePassengerRequest request, PassengerService service, CancellationToken ct) =>
            ToHttp(await service.CreateAsync(routeId, request, ct), p => TypedResults.Created($"/api/routes/{routeId}/passengers/{p.Id}", p)));

        group.MapPut("/{passengerId:guid}", async (Guid routeId, Guid passengerId, SavePassengerRequest request, PassengerService service, CancellationToken ct) =>
            ToHttp(await service.UpdateAsync(routeId, passengerId, request, ct), TypedResults.Ok));

        group.MapDelete("/{passengerId:guid}", async (Guid routeId, Guid passengerId, PassengerService service, CancellationToken ct) =>
            ToHttp(await service.DeleteAsync(routeId, passengerId, ct), _ => TypedResults.NoContent()));

        // Spec 021: enlace de seguimiento y contacto de la familia.
        group.MapPost("/{passengerId:guid}/tracking-link", async (Guid routeId, Guid passengerId, FamilyTrackingService service, CancellationToken ct) =>
            ToHttp(await service.GenerateAsync(routeId, passengerId, ct), TypedResults.Ok));

        group.MapDelete("/{passengerId:guid}/tracking-link", async (Guid routeId, Guid passengerId, FamilyTrackingService service, CancellationToken ct) =>
            ToHttp(await service.RevokeAsync(routeId, passengerId, ct), _ => TypedResults.NoContent()));

        group.MapPut("/{passengerId:guid}/family-contact", async (Guid routeId, Guid passengerId, SaveFamilyContactRequest request, PassengerService service, CancellationToken ct) =>
            ToHttp(await service.SetFamilyContactAsync(routeId, passengerId, request, ct), _ => TypedResults.NoContent()));
    }

    public static void MapTripEndpoints(this RouteGroupBuilder routes)
    {
        routes.MapGet("/mine", async (TripService service, CancellationToken ct) => TypedResults.Ok(await service.MyRoutesAsync(ct)))
            .RequireAuthorization(RoutesModule.DriveRoutesPolicy);

        // Spec 023: un Driver debe enviar la revisión de salida; la oficina puede iniciar sin cuerpo. El cuerpo se lee
        // a mano porque es opcional: con [FromBody] una petición sin Content-Type no encontraba el endpoint.
        routes.MapPost("/{routeId:guid}/trips", async (Guid routeId, HttpRequest http, TripService service, CancellationToken ct) =>
            {
                StartTripRequest? request = null;
                if (http.HasJsonContentType() && http.ContentLength is not 0)
                {
                    try
                    {
                        request = await http.ReadFromJsonAsync<StartTripRequest>(ct);
                    }
                    catch (JsonException)
                    {
                        return TypedResults.ValidationProblem(new Dictionary<string, string[]> { ["Inspection"] = ["El cuerpo no es un JSON válido."] });
                    }
                }

                return ToHttp(await service.StartAsync(routeId, request, ct), t => TypedResults.Created($"/api/routes/trips/{t.Id}", t));
            })
            .RequireAuthorization(RoutesModule.OperateTripsPolicy);

        routes.MapGet("/inspection-items", () => TypedResults.Ok(InspectionItems.All))
            .RequireAuthorization(RoutesModule.OperateTripsPolicy);

        routes.MapGet("/{routeId:guid}/trips/current", async (Guid routeId, TripService service, CancellationToken ct) =>
                ToHttp(await service.CurrentAsync(routeId, ct), TypedResults.Ok))
            .RequireAuthorization(RoutesModule.OperateTripsPolicy);

        var trips = routes.MapGroup("/trips");

        trips.MapGet("/active", async (TripService service, CancellationToken ct) => TypedResults.Ok(await service.ActiveAsync(ct)))
            .RequireAuthorization(RoutesModule.ManageRoutesPolicy);

        var trip = trips.MapGroup("/{tripId:guid}").RequireAuthorization(RoutesModule.OperateTripsPolicy);

        trip.MapGet("/", async (Guid tripId, TripService service, CancellationToken ct) =>
            ToHttp(await service.GetAsync(tripId, ct), TypedResults.Ok));

        trip.MapGet("/inspection", async (Guid tripId, TripService service, CancellationToken ct) =>
            ToHttp(await service.InspectionAsync(tripId, ct), TypedResults.Ok));

        trip.MapPost("/boardings", async (Guid tripId, RecordBoardingRequest request, TripService service, CancellationToken ct) =>
            ToHttp(await service.RecordAsync(tripId, request, ct), TypedResults.Ok));

        trip.MapPost("/finish", async (Guid tripId, TripService service, CancellationToken ct) =>
            ToHttp(await service.FinishAsync(tripId, ct), TypedResults.Ok));

        // GPS del móvil del conductor (spec 020): solo el rol Driver.
        trips.MapPost("/{tripId:guid}/position", async (Guid tripId, DevicePositionRequest request, DevicePositionService service, CancellationToken ct) =>
                await service.ReportAsync(tripId, request, ct) switch
                {
                    null => Results.NotFound(),
                    { Count: > 0 } errors => TypedResults.ValidationProblem(errors),
                    _ => Results.NoContent(),
                })
            .RequireAuthorization(RoutesModule.DriveRoutesPolicy);
    }

    /// <summary>Página pública de la familia (spec 021): anónima y limitada por IP.</summary>
    public static void MapPublicTrackingEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/public/tracking/{token}", async (string token, FamilyTrackingService service, CancellationToken ct) =>
                await service.GetPublicAsync(token, ct) switch
                {
                    { State: { } state } => Results.Ok(state),
                    { IsExpired: true } => TypedResults.Problem(
                        title: "Enlace caducado",
                        detail: "Este enlace era del curso pasado y ya no funciona. Pide a la empresa el enlace del curso nuevo.",
                        statusCode: StatusCodes.Status410Gone),
                    _ => Results.NotFound(),
                })
            .AllowAnonymous()
            .RequireRateLimiting(RoutesModule.PublicTrackingRateLimit)
            .WithTags("Routes");
    }

    private static IResult ToHttp<T>(ServiceResult<T> result, Func<T, IResult> onSuccess)
        where T : class => result.Failure switch
    {
        ServiceFailure.None => onSuccess(result.Value!),
        ServiceFailure.Invalid => TypedResults.ValidationProblem(result.Errors!),
        ServiceFailure.NotFound => TypedResults.NotFound(),
        ServiceFailure.Conflict => TypedResults.Problem(title: result.Title ?? "Operación no permitida", detail: result.Detail, statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Resultado inesperado: {result.Failure}"),
    };
}
