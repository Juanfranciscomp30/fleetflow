using FleetFlow.Modules.Fleet.Application;
using FleetFlow.Modules.Fleet.Contracts.Vehicles;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FleetFlow.Modules.Fleet.Api;

/// <summary>Endpoints REST de vehículos bajo /api/fleet/vehicles (spec 002).</summary>
internal static class VehicleEndpoints
{
    public static void MapVehicleEndpoints(this RouteGroupBuilder fleet)
    {
        var group = fleet.MapGroup("/vehicles")
            .RequireAuthorization(FleetModule.ManageFleetPolicy);

        group.MapGet("/", async (VehicleService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(ct)));

        group.MapGet("/{id:guid}", async Task<Results<Ok<VehicleDto>, NotFound>> (Guid id, VehicleService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { Vehicle: { } vehicle } ? TypedResults.Ok(vehicle) : TypedResults.NotFound())
            .WithName("GetVehicle");

        group.MapPost("/", async Task<IResult> (SaveVehicleRequest request, VehicleService service, CancellationToken ct) =>
        {
            var result = await service.CreateAsync(request, ct);
            return result.Vehicle is { } vehicle
                ? TypedResults.Created($"/api/fleet/vehicles/{vehicle.Id}", vehicle)
                : ToError(result);
        });

        group.MapPut("/{id:guid}", async Task<IResult> (Guid id, SaveVehicleRequest request, VehicleService service, CancellationToken ct) =>
        {
            var result = await service.UpdateAsync(id, request, ct);
            return result.Vehicle is { } vehicle ? TypedResults.Ok(vehicle) : ToError(result);
        });

        group.MapDelete("/{id:guid}", async Task<IResult> (Guid id, VehicleService service, CancellationToken ct) =>
        {
            var result = await service.DeleteAsync(id, ct);
            return result.Vehicle is not null ? TypedResults.NoContent() : ToError(result);
        });
    }

    private static IResult ToError(VehicleResult result) => result.Failure switch
    {
        VehicleFailure.Invalid => TypedResults.ValidationProblem(result.Errors!),
        VehicleFailure.NotFound => TypedResults.NotFound(),
        VehicleFailure.DuplicatePlate => TypedResults.Problem(
            title: "Matrícula repetida",
            detail: "Ya existe un vehículo activo con esa matrícula en la empresa.",
            statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Resultado sin error inesperado: {result.Failure}"),
    };
}
