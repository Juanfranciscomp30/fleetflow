import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ActiveTrip } from './active-trip';

/** Datos del panel de inicio que no tienen ya un servicio propio (spec 017). */
@Injectable({ providedIn: 'root' })
export class HomeService {
  private readonly http = inject(HttpClient);

  /** Viajes en curso de la empresa (Admin y Office). */
  activeTrips(): Observable<ActiveTrip[]> {
    return this.http.get<ActiveTrip[]>('/api/routes/trips/active');
  }
}
