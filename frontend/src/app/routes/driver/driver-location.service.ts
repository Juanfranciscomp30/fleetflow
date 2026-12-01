import { Injectable, InjectionToken } from '@angular/core';
import { Observable, of } from 'rxjs';
import { DevicePosition } from './driver.models';

/** Geolocalización del navegador, o null si no la tiene (spec 020). */
export const GEOLOCATION = new InjectionToken<Geolocation | null>('GEOLOCATION', {
  providedIn: 'root',
  factory: () => null,
});

/** Posición del GPS del móvil al endpoint del viaje (spec 020). Pendiente. */
@Injectable({ providedIn: 'root' })
export class DriverPositionApi {
  send(tripId: string, position: DevicePosition): Observable<void> {
    void tripId;
    void position;
    return of(undefined);
  }
}
