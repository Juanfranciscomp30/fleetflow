using System.Globalization;

using FleetFlow.Modules.Fleet.Contracts.Vehicles;

namespace FleetFlow.Modules.Routes.Application;

/// <summary>
/// Spec 028 (decisión sobre la 022): un autocar con un documento caducado no puede trabajar. Routes pregunta a Fleet
/// por su contrato y responde 409 "Documentación caducada" al iniciar un viaje o al asignarlo a una ruta.
/// </summary>
internal static class ExpiredDocuments
{
    public const string Title = "Documentación caducada";

    /// <summary>Detalle del 409, o null si el autocar puede trabajar (al día, o no existe para esta empresa).</summary>
    public static async Task<string?> BlockReasonAsync(IVehicleDirectory vehicles, Guid? vehicleId, bool assigning, CancellationToken ct)
    {
        if (vehicleId is not { } id || await vehicles.GetExpiredDocumentsAsync(id, ct) is not { Documents.Count: > 0 } block)
        {
            return null;
        }

        var documents = string.Join(", ", block.Documents.Select(d =>
            $"{d.Label} del {d.ExpiresOn.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)}"));
        var action = assigning ? "no se puede asignar" : "no puede salir";
        return $"El autocar {block.Plate} {action}: tiene la documentación caducada ({documents}). Renueva el documento en Flota.";
    }
}
