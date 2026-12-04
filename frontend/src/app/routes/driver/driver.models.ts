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
  /** Spec 023: None ("Sin revisión"), Ok o WithFailures. */
  inspectionStatus?: 'None' | 'Ok' | 'WithFailures' | string;
}

/** Posición del GPS del móvil que se envía a la API (spec 020). */
export interface DevicePosition {
  latitude: number;
  longitude: number;
  accuracyMeters: number;
  at: string;
}

/** Punto de la revisión de salida (spec 023). Misma clave y texto que GET /api/routes/inspection-items. */
export interface InspectionItemDefinition {
  key: string;
  label: string;
}

/** Los 8 puntos fijos de la revisión de salida (spec 023). */
export const INSPECTION_ITEMS: readonly InspectionItemDefinition[] = [];

/** Un punto revisado: si no está OK, lleva nota (máx. 200 caracteres). */
export interface InspectionItem {
  key: string;
  ok: boolean;
  note?: string;
}

/** Revisión de salida que se envía al iniciar el viaje (spec 023). */
export interface TripInspection {
  items: InspectionItem[];
}
