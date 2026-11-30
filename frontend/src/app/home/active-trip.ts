/** Viaje en curso (ActiveTripDto de Routes, spec 006/007). */
export interface ActiveTrip {
  id: string;
  routeId: string;
  routeName: string;
  vehicleId: string | null;
  driverId: string | null;
  startedAt: string;
  passengersOnBoard: number;
  latitude?: number | null;
  longitude?: number | null;
  positionAt?: string | null;
}
