namespace FleetFlow.Modules.Fleet.Contracts.Vehicles;

/// <summary>Cuerpo del alta (POST) y de la edición (PUT) de un vehículo. No lleva TenantId: sale del JWT.</summary>
public sealed record SaveVehicleRequest(string? Plate, string? Brand, string? Model, int Seats);
