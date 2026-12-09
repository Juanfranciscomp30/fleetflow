import { HttpErrorResponse } from '@angular/common/http';
import {
  AfterViewInit,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { catchError, of, startWith, switchMap, takeWhile, timer } from 'rxjs';
import { FamilyMap } from './family-map';
import { PublicTracking } from './family-tracking.models';
import { FamilyTrackingService } from './family-tracking.service';

/** Cada cuánto se refresca la página (spec 021): sondeo, sin SignalR para usuarios anónimos. */
export const REFRESH_MS = 15_000;

/** Una posición más vieja que esto no vale (igual que en el servidor). */
const MAX_POSITION_AGE_MS = 2 * 60_000;

const MADRID_TIME = new Intl.DateTimeFormat('es-ES', {
  hour: '2-digit',
  minute: '2-digit',
  timeZone: 'Europe/Madrid',
});

/** HH:MM en hora de Madrid. */
export function madridTime(iso: string | null): string {
  return iso ? MADRID_TIME.format(new Date(iso)) : '';
}

/**
 * Página pública de seguimiento para familias (spec 021, CA-12): sin menú ni login, se refresca sola
 * y usa los tokens de diseño (--ff-*), así que el modo oscuro funciona igual que en el resto de la app.
 */
@Component({
  selector: 'app-family-tracking-page',
  providers: [FamilyMap],
  templateUrl: './family-tracking-page.html',
  styleUrl: './family-tracking-page.scss',
})
export class FamilyTrackingPage implements AfterViewInit {
  private readonly api = inject(FamilyTrackingService);
  private readonly map = inject(FamilyMap);
  private readonly destroyRef = inject(DestroyRef);
  private readonly token = inject(ActivatedRoute).snapshot.paramMap.get('token') ?? '';
  private readonly mapElement = viewChild<ElementRef<HTMLElement>>('map');
  private mapReady = false;

  protected readonly state = signal<PublicTracking | null>(null);
  protected readonly invalid = signal(false);
  /** Spec 028: 410, el enlace era de un curso que ya acabó. */
  protected readonly expired = signal(false);
  protected readonly failed = signal(false);

  protected readonly companyInitial = computed(
    () => this.state()?.companyName.trim().charAt(0).toUpperCase() || 'F',
  );
  protected readonly noSignal = computed(() => {
    const s = this.state();
    if (!s || s.tripStatus !== 'InProgress') {
      return false;
    }
    if (s.signalLost !== undefined) {
      return s.signalLost;
    }
    // Respuesta sin el campo: se calcula aquí con la hora del último dato.
    return !s.lastUpdateAt || Date.now() - new Date(s.lastUpdateAt).getTime() > MAX_POSITION_AGE_MS;
  });
  protected readonly boardedAt = computed(() => madridTime(this.state()?.boardedAt ?? null));
  protected readonly alightedAt = computed(() => madridTime(this.state()?.alightedAt ?? null));
  protected readonly noticeAt = computed(() => madridTime(this.state()?.notice?.at ?? null));
  protected readonly lastUpdate = computed(() => madridTime(this.state()?.lastUpdateAt ?? null));

  constructor() {
    // La primera carga es inmediata (startWith); después, cada REFRESH_MS.
    timer(REFRESH_MS, REFRESH_MS)
      .pipe(
        startWith(0),
        // Un enlace revocado no vuelve a valer: se deja de preguntar.
        takeWhile(() => !this.invalid()),
        switchMap(() =>
          this.api.get(this.token).pipe(
            catchError((err: unknown) => {
              if (err instanceof HttpErrorResponse && err.status === 404) {
                this.invalid.set(true);
              } else if (err instanceof HttpErrorResponse && err.status === 410) {
                // Spec 028: el enlace era del curso pasado; tampoco vuelve a valer.
                this.expired.set(true);
                this.invalid.set(true);
              } else {
                // Un fallo puntual (red, 429) no borra lo que ya se ve: se reintenta en el siguiente ciclo.
                this.failed.set(true);
              }
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((state) => {
        if (state) {
          this.failed.set(false);
          this.invalid.set(false);
          this.state.set(state);
        }
      });

    // El mapa solo se pinta cuando el backend envía la posición del autobús.
    effect(() => {
      const bus = this.state()?.bus;
      const element = this.mapElement()?.nativeElement;
      if (!bus || !element) {
        return;
      }
      if (!this.mapReady) {
        this.map.init(element);
        this.mapReady = true;
      }
      this.map.setBus(bus.latitude, bus.longitude);
    });

    this.destroyRef.onDestroy(() => this.map.destroy());
  }

  ngAfterViewInit(): void {
    document.title = 'Seguimiento del autobús · FleetFlow';
  }
}
