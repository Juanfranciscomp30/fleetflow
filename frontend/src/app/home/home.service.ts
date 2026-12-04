import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { RouteSummary } from '../routes/live-map/tracking.models';
import { ActiveTrip } from './active-trip';

/** Datos del panel de inicio que no tienen ya un servicio propio (spec 017). */
@Injectable({ providedIn: 'root' })
export class HomeService {
  private readonly http = inject(HttpClient);

  /** Viajes en curso de la empresa (Admin y Office). */
  activeTrips(): Observable<ActiveTrip[]> {
    return this.http.get<ActiveTrip[]>('/api/routes/trips/active');
  }

  /** Rutas de la empresa: el panel muestra las que no tienen plaza adaptada (spec 026). */
  routes(): Observable<RouteSummary[]> {
    return this.http.get<RouteSummary[]>('/api/routes');
  }
}
