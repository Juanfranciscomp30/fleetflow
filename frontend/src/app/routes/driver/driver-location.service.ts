import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, InjectionToken, OnDestroy, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { PwaService } from '../../pwa/pwa.service';
import { DevicePosition } from './driver.models';

/** Geolocalización del navegador, o null si no la tiene (spec 020). */
export const GEOLOCATION = new InjectionToken<Geolocation | null>('GEOLOCATION', {
  providedIn: 'root',
  factory: () =>
    typeof navigator !== 'undefined' && 'geolocation' in navigator ? navigator.geolocation : null,
});

/** Como mucho una posición cada 10 s (spec 020, CA-11): basta para el mapa y no gasta batería ni datos. */
export const SEND_EVERY_MS = 10_000;

/** Posición del GPS del móvil al endpoint del viaje (spec 020, CA-10). */
@Injectable({ providedIn: 'root' })
export class DriverPositionApi {
  private readonly http = inject(HttpClient);

  send(tripId: string, position: DevicePosition): Observable<void> {
    return this.http.post<void>(`/api/routes/trips/${tripId}/position`, position);
  }
}

/**
 * "Compartir mi ubicación" en Mi ruta (spec 020, CA-11). Vigila el GPS mientras el conductor lo tenga encendido
 * y envía la posición al viaje en curso. Se provee en la pantalla: al salir de ella deja de vigilar.
 */
@Injectable()
export class DriverLocationService implements OnDestroy {
  private readonly geolocation = inject(GEOLOCATION);
  private readonly api = inject(DriverPositionApi);
  private readonly pwa = inject(PwaService);

  private watchId: number | null = null;
  private tripId: string | null = null;
  private lastSentTimestamp: number | null = null;
  private onGone: (() => void) | null = null;
  private request?: Subscription;

  readonly available = this.geolocation !== null;
  readonly sharing = signal(false);
  readonly lastSentAt = signal<Date | null>(null);
  readonly error = signal<string | null>(null);

  /** Empieza a enviar la posición de <paramref name="tripId"/>. <paramref name="onGone"/>: el viaje ya no es suyo (404). */
  start(tripId: string, onGone: () => void): void {
    this.stop();
    if (!this.geolocation) {
      return;
    }

    this.tripId = tripId;
    this.onGone = onGone;
    this.error.set(null);
    this.sharing.set(true);
    this.watchId = this.geolocation.watchPosition(
      (position) => this.onPosition(position),
      (error) => {
        // Sin señal un rato (túnel) o tiempo agotado: el navegador sigue vigilando y la siguiente lectura llegará sola.
        if (error.code !== error.PERMISSION_DENIED) {
          return;
        }
        this.stop();
        this.error.set('No se pudo obtener tu ubicación. Revisa los permisos del navegador.');
      },
      { enableHighAccuracy: true, maximumAge: 5_000, timeout: 30_000 },
    );
  }

  stop(): void {
    if (this.watchId !== null) {
      this.geolocation?.clearWatch(this.watchId);
    }
    this.request?.unsubscribe();
    this.watchId = null;
    this.tripId = null;
    this.onGone = null;
    this.lastSentTimestamp = null;
    this.sharing.set(false);
    this.lastSentAt.set(null);
  }

  ngOnDestroy(): void {
    this.stop();
  }

  private onPosition(position: GeolocationPosition): void {
    const tripId = this.tripId;
    // Sin conexión no se envía ni se guarda nada: al volver, se envía la siguiente lectura.
    if (!tripId || !this.pwa.online()) {
      return;
    }
    if (
      this.lastSentTimestamp !== null &&
      position.timestamp - this.lastSentTimestamp < SEND_EVERY_MS
    ) {
      return;
    }

    this.lastSentTimestamp = position.timestamp;
    const at = new Date(position.timestamp);
    this.request = this.api
      .send(tripId, {
        latitude: position.coords.latitude,
        longitude: position.coords.longitude,
        accuracyMeters: position.coords.accuracy,
        at: at.toISOString(),
      })
      .subscribe({
        next: () => {
          if (this.tripId === tripId) {
            this.lastSentAt.set(at);
          }
        },
        error: (err: unknown) => {
          if (this.tripId !== tripId || !(err instanceof HttpErrorResponse) || err.status !== 404) {
            // Un fallo puntual (red, 5xx): se intenta con la siguiente lectura.
            return;
          }
          // La oficina finalizó el viaje o reasignó la ruta.
          const onGone = this.onGone;
          this.stop();
          onGone?.();
        },
      });
  }
}
