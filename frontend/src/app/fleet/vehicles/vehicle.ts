/** Vehículo tal como lo devuelve GET /api/fleet/vehicles (VehicleDto en el backend). */
export interface Vehicle {
  id: string;
  plate: string;
  brand: string;
  model: string;
  seats: number;
  /** Plazas para silla de ruedas (spec 026). */
  wheelchairSpaces?: number;
}

/** Cuerpo de alta y edición (SaveVehicleRequest). Sin tenantId: el backend lo saca del JWT. */
export interface SaveVehicle {
  plate: string;
  brand: string;
  model: string;
  seats: number;
  /** Plazas para silla de ruedas (0-10); si se omite, la API guarda 0 (spec 026). */
  wheelchairSpaces?: number;
}
