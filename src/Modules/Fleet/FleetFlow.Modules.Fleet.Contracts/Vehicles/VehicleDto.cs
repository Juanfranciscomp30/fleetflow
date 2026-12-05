namespace FleetFlow.Modules.Fleet.Contracts.Vehicles;

/// <summary>Vehículo tal como lo ve la API pública del módulo Fleet.</summary>
public sealed record VehicleDto(Guid Id, string Plate, string Brand, string Model, int Seats, int WheelchairSpaces = 0);
