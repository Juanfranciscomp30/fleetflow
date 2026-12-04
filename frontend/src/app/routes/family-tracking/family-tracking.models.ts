/** Estado público del viaje para la familia (spec 021, GET /api/public/tracking/{token}). */
export interface PublicTracking {
  passengerFirstName: string;
  routeName: string;
  stopName: string;
  tripStatus: 'NoTrip' | 'InProgress' | 'Finished';
  passengerStatus: 'Pending' | 'Boarded' | 'Alighted';
  etaMinutes: number | null;
  bus: { latitude: number; longitude: number; at: string } | null;
  lastUpdateAt: string | null;
  companyName: string;
  boardedAt: string | null;
  alightedAt: string | null;
  /** Viaje en curso sin posición o con la última de hace más de 2 minutos (lo decide el servidor). */
  signalLost?: boolean;
  /** Último aviso de la oficina mientras la incidencia siga abierta o en curso (spec 025). */
  notice?: PublicNotice | null;
}

/** Aviso de retraso a las familias (spec 025). */
export interface PublicNotice {
  message: string;
  delayMinutes: number | null;
  at: string;
}
