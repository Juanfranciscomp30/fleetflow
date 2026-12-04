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
}
