/** Modelos de la API de Routes usados por el mapa (specs 003, 004 y 005). */

export interface RouteStop {
  id: string;
  order: number;
  name: string;
  latitude: number;
  longitude: number;
  scheduledTime: string | null;
}

export interface RouteSummary {
  id: string;
  name: string;
  stopCount: number;
  vehicleId: string | null;
  driverId: string | null;
  /** El vehículo asignado no tiene plazas de silla suficientes (spec 026). */
  accessibilityWarning?: boolean;
}

export interface RouteDetail {
  id: string;
  name: string;
  vehicleId: string | null;
  driverId: string | null;
  stops: RouteStop[];
  version: number;
  /** Spec 026: ver RouteSummary. */
  accessibilityWarning?: boolean;
}

export interface ActiveTrip {
  id: string;
  routeId: string;
  routeName: string;
  vehicleId: string | null;
  driverId: string | null;
  startedAt: string;
  passengersOnBoard: number;
  latitude: number | null;
  longitude: number | null;
  positionAt: string | null;
  /** Origen de la última posición (spec 020). */
  positionSource?: PositionSource | null;
}

export type PositionSource = 'Simulated' | 'Device';

/** Mensaje PositionUpdated del hub /hubs/tracking. */
export interface TripPosition {
  tripId: string;
  routeId: string;
  routeName: string;
  vehicleId: string | null;
  latitude: number;
  longitude: number;
  at: string;
  passengersOnBoard: number;
  /** null: fin de ruta; undefined: aún no se sabe (viaje cargado por la API, sin posición por SignalR). */
  nextStopName?: string | null;
  source?: PositionSource;
}

/** Lo que pinta el mapa por cada viaje en curso. */
export interface VehicleMarker {
  tripId: string;
  routeName: string;
  latitude: number;
  longitude: number;
  passengersOnBoard: number;
  /** null: fin de ruta; undefined: aún no se sabe (viaje cargado por la API, sin posición por SignalR). */
  nextStopName?: string | null;
  /** Origen de la posición (spec 020): "Device" se indica en el marcador. */
  source?: PositionSource;
}
