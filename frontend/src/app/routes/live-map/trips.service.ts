import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ActiveTrip, RouteDetail, RouteSummary } from './tracking.models';

/** Cliente HTTP de rutas y viajes para el mapa (specs 003-005). */
@Injectable({ providedIn: 'root' })
export class TripsService {
  private readonly http = inject(HttpClient);

  routes(): Observable<RouteSummary[]> {
    return this.http.get<RouteSummary[]>('/api/routes');
  }

  route(id: string): Observable<RouteDetail> {
    return this.http.get<RouteDetail>(`/api/routes/${id}`);
  }

  activeTrips(): Observable<ActiveTrip[]> {
    return this.http.get<ActiveTrip[]>('/api/routes/trips/active');
  }

  startTrip(routeId: string): Observable<unknown> {
    return this.http.post(`/api/routes/${routeId}/trips`, null);
  }

  finishTrip(tripId: string): Observable<unknown> {
    return this.http.post(`/api/routes/trips/${tripId}/finish`, null);
  }
}
