/** Modelos de la API de rutas, pasajeros, vehículos y usuarios usados por la pantalla Rutas (spec 016). */
export type { RouteDetail, RouteStop, RouteSummary } from '../live-map/tracking.models';

/** Parada en el cuerpo de alta/edición (SaveStopRequest). Con `id`, la parada existente se conserva. */
export interface SaveStop {
  id?: string;
  name: string;
  latitude: number;
  longitude: number;
  scheduledTime: string | null;
}

/** Alta o edición completa (SaveRouteRequest). `version` es la del detalle que se editó. */
export interface SaveRoute {
  name: string;
  stops: SaveStop[];
  version?: number;
}

/** Asignación (AssignRouteRequest): `null` quita el vehículo o el conductor. */
export interface AssignRoute {
  vehicleId: string | null;
  driverId: string | null;
  version?: number;
}

export interface Passenger {
  id: string;
  routeId: string;
  fullName: string;
  stopId: string;
  stopOrder: number;
  stopName: string;
  /** Spec 021: contacto de la familia y si ya tiene enlace de seguimiento. */
  familyEmail?: string | null;
  notifyBoarding?: boolean;
  hasTrackingLink?: boolean;
  /** Spec 026: necesita plaza de silla de ruedas. */
  needsWheelchairSpace?: boolean;
}

export interface SavePassenger {
  fullName: string;
  stopId: string;
  /** Spec 026: solo se envía cuando es true (la API asume false). */
  needsWheelchairSpace?: boolean;
}

/** Vehículo de Fleet para elegir por matrícula. */
export interface VehicleOption {
  id: string;
  plate: string;
}

/** Usuario de la empresa (Tenants). Solo los de rol Driver se ofrecen como conductor. */
export interface CompanyUser {
  id: string;
  email: string;
  fullName: string;
  role: string;
}
