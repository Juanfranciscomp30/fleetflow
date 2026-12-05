namespace FleetFlow.Modules.Fleet.Contracts.Vehicles;

/// <summary>
/// Cuerpo del alta (POST) y de la edición (PUT) de un vehículo. No lleva TenantId: sale del JWT.
/// <paramref name="WheelchairSpaces"/>: plazas para silla de ruedas, de 0 a 10 (spec 026).
/// </summary>
public sealed record SaveVehicleRequest(string? Plate, string? Brand, string? Model, int Seats, int WheelchairSpaces = 0);
