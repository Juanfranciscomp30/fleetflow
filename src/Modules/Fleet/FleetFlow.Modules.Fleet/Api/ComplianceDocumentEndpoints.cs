using System.Security.Claims;

using FleetFlow.Modules.Fleet.Application;
using FleetFlow.Modules.Fleet.Contracts.Documents;
using FleetFlow.Modules.Tenants.Contracts;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FleetFlow.Modules.Fleet.Api;

/// <summary>Endpoints REST de documentos con caducidad bajo /api/fleet/documents (spec 022).</summary>
internal static class ComplianceDocumentEndpoints
{
    public static void MapComplianceDocumentEndpoints(this RouteGroupBuilder fleet)
    {
        var group = fleet.MapGroup("/documents");

        group.MapGet("/", async Task<IResult> (string? status, Guid? vehicleId, ComplianceDocumentService service, CancellationToken ct) =>
        {
            ComplianceStatus? filter = null;
            if (status is not null)
            {
                // Solo nombres exactos (sin distinguir mayúsculas): Enum.TryParse aceptaría "1" o "Expired,Ok".
                var name = Enum.GetNames<ComplianceStatus>().FirstOrDefault(n => string.Equals(n, status, StringComparison.OrdinalIgnoreCase));
                if (name is null)
                {
                    return TypedResults.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["status"] = ["Estado no válido. Valores permitidos: Expired, Expiring, Ok."],
                    });
                }

                filter = Enum.Parse<ComplianceStatus>(name);
            }

            return TypedResults.Ok(await service.ListAsync(filter, vehicleId, ct));
        }).RequireAuthorization(FleetModule.ManageFleetPolicy);

        group.MapGet("/mine", async (ClaimsPrincipal user, ComplianceDocumentService service, CancellationToken ct) =>
            Guid.TryParse(user.FindFirst(FleetFlowClaims.UserId)?.Value, out var userId)
                ? TypedResults.Ok(await service.ListForDriverAsync(userId, ct))
                : TypedResults.Ok<IReadOnlyList<ComplianceDocumentDto>>([]))
            .RequireAuthorization(FleetModule.DriverPolicy);

        group.MapGet("/{id:guid}", async Task<IResult> (Guid id, ComplianceDocumentService service, CancellationToken ct) =>
            ToResult(await service.GetAsync(id, ct), TypedResults.Ok))
            .RequireAuthorization(FleetModule.ManageFleetPolicy);

        group.MapPost("/", async Task<IResult> (SaveComplianceDocumentRequest request, ComplianceDocumentService service, CancellationToken ct) =>
            ToResult(await service.CreateAsync(request, ct), d => TypedResults.Created($"/api/fleet/documents/{d.Id}", d)))
            .RequireAuthorization(FleetModule.ManageFleetPolicy);

        group.MapPut("/{id:guid}", async Task<IResult> (Guid id, SaveComplianceDocumentRequest request, ComplianceDocumentService service, CancellationToken ct) =>
            ToResult(await service.UpdateAsync(id, request, ct), TypedResults.Ok))
            .RequireAuthorization(FleetModule.ManageFleetPolicy);

        group.MapDelete("/{id:guid}", async Task<IResult> (Guid id, ComplianceDocumentService service, CancellationToken ct) =>
            ToResult(await service.DeleteAsync(id, ct), _ => TypedResults.NoContent()))
            .RequireAuthorization(FleetModule.ManageFleetPolicy);
    }

    private static IResult ToResult(ComplianceDocumentResult result, Func<ComplianceDocumentDto, IResult> ok) => result.Failure switch
    {
        ComplianceDocumentFailure.None => ok(result.Document!),
        ComplianceDocumentFailure.Invalid => TypedResults.ValidationProblem(result.Errors!),
        ComplianceDocumentFailure.NotFound => TypedResults.NotFound(),
        ComplianceDocumentFailure.Duplicate => TypedResults.Problem(
            title: "Documento repetido",
            detail: "Ya hay un documento activo de ese tipo para el mismo vehículo o conductor. Para renovarlo, edita su fecha.",
            statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Resultado inesperado: {result.Failure}"),
    };
}
