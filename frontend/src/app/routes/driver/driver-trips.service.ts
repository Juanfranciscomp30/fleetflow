import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, Observable, of, throwError } from 'rxjs';
import { RouteDetail } from '../live-map/tracking.models';
import { Trip, TripInspection } from './driver.models';

/** Cliente HTTP de la pantalla del conductor (spec 015): sus rutas y el viaje en curso. */
@Injectable({ providedIn: 'root' })
export class DriverTripsService {
  private readonly http = inject(HttpClient);

  myRoutes(): Observable<RouteDetail[]> {
    return this.http.get<RouteDetail[]>('/api/routes/mine');
  }

  /** Viaje en curso de la ruta, o null si no hay ninguno (la API responde 404). */
  currentTrip(routeId: string): Observable<Trip | null> {
    return this.http
      .get<Trip>(`/api/routes/${routeId}/trips/current`)
      .pipe(
        catchError((err: unknown) =>
          err instanceof HttpErrorResponse && err.status === 404 ? of(null) : throwError(() => err),
        ),
      );
  }

  /** Inicia el viaje con la revisión de salida (spec 023). */
  start(routeId: string, inspection?: TripInspection): Observable<Trip> {
    return this.http.post<Trip>(`/api/routes/${routeId}/trips`, inspection ? { inspection } : null);
  }

  record(tripId: string, passengerId: string, kind: 'Boarded' | 'Alighted'): Observable<Trip> {
    return this.http.post<Trip>(`/api/routes/trips/${tripId}/boardings`, { passengerId, kind });
  }

  finish(tripId: string): Observable<Trip> {
    return this.http.post<Trip>(`/api/routes/trips/${tripId}/finish`, null);
  }
}
