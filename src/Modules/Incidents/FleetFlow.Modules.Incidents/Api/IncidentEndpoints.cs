using FleetFlow.Modules.Incidents.Application;
using FleetFlow.Modules.Incidents.Contracts;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FleetFlow.Modules.Incidents.Api;

/// <summary>Endpoints REST de incidencias bajo /api/incidents (spec 005).</summary>
internal static class IncidentEndpoints
{
    public static void MapIncidentEndpoints(this RouteGroupBuilder incidents)
    {
        // Ver y reportar: Admin, Office y Driver. Cambiar de estado: solo Admin y Office.
        var group = incidents.MapGroup(string.Empty).RequireAuthorization(IncidentsModule.ReportPolicy);

        group.MapGet("/", async (IncidentStatus? status, IncidentService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(status, ct)));

        group.MapGet("/vehicles", async (IncidentService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListVehiclesAsync(ct)));

        group.MapGet("/{id:guid}", async Task<Results<Ok<IncidentDto>, NotFound>> (Guid id, IncidentService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { Incident: { } incident } ? TypedResults.Ok(incident) : TypedResults.NotFound());

        group.MapPost("/", async Task<IResult> (ReportIncidentRequest request, IncidentService service, CancellationToken ct) =>
        {
            var result = await service.ReportAsync(request, ct);
            return result is { Failure: IncidentFailure.None, Incident: { } incident }
                ? TypedResults.Created($"/api/incidents/{incident.Id}", incident)
                : ToError(result);
        });

        group.MapPost("/{id:guid}/status", async Task<IResult> (Guid id, ChangeIncidentStatusRequest request, IncidentService service, CancellationToken ct) =>
        {
            var result = await service.ChangeStatusAsync(id, request, ct);
            return result is { Failure: IncidentFailure.None, Incident: { } incident } ? TypedResults.Ok(incident) : ToError(result);
        })
        .RequireAuthorization(IncidentsModule.ManagePolicy);

        // Spec 025: avisar a las familias de la ruta. Solo Admin y Office.
        group.MapPost("/{id:guid}/family-notice", async Task<IResult> (Guid id, SendFamilyNoticeRequest request, FamilyNoticeService service, CancellationToken ct) =>
        {
            var result = await service.SendAsync(id, request, ct);
            return result.Failure switch
            {
                FamilyNoticeFailure.None => TypedResults.Accepted((string?)null, result.Sent!),
                FamilyNoticeFailure.NotFound => TypedResults.NotFound(),
                FamilyNoticeFailure.Invalid => TypedResults.ValidationProblem(result.Errors!),
                FamilyNoticeFailure.NotAllowed => TypedResults.Problem(
                    title: "No se puede avisar a las familias", detail: result.Detail, statusCode: StatusCodes.Status409Conflict),
                FamilyNoticeFailure.TooSoon => TypedResults.Problem(
                    title: "Aviso demasiado seguido", detail: result.Detail, statusCode: StatusCodes.Status429TooManyRequests),
                _ => throw new InvalidOperationException($"Resultado inesperado: {result.Failure}"),
            };
        })
        .RequireAuthorization(IncidentsModule.ManagePolicy);
    }

    private static IResult ToError(IncidentResult result) => result.Failure switch
    {
        IncidentFailure.Invalid => TypedResults.ValidationProblem(result.Errors!),
        IncidentFailure.NotFound => TypedResults.NotFound(),
        IncidentFailure.InvalidTransition => TypedResults.Problem(
            title: "Transición no permitida",
            detail: $"Desde {result.Incident!.Status} solo se puede pasar a: {string.Join(", ", result.Incident.AllowedTransitions)}.",
            statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Resultado sin error inesperado: {result.Failure}"),
    };
}