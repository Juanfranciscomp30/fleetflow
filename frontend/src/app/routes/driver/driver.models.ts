/** Modelos del viaje tal como los devuelve la API de Routes (spec 006), usados por la pantalla del conductor (spec 015). */

export type PassengerTripState = 'Pending' | 'Boarded' | 'Alighted';

export interface TripPassenger {
  passengerId: string;
  fullName: string;
  stopId: string;
  stopOrder: number;
  state: PassengerTripState | string;
}

export interface Trip {
  id: string;
  routeId: string;
  routeName: string;
  vehicleId: string | null;
  driverId: string | null;
  status: 'InProgress' | 'Finished' | string;
  startedAt: string;
  finishedAt: string | null;
  passengers: TripPassenger[];
}

/** Posición del GPS del móvil que se envía a la API (spec 020). */
export interface DevicePosition {
  latitude: number;
  longitude: number;
  accuracyMeters: number;
  at: string;
}
