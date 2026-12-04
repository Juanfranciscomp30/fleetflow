import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  OnInit,
  signal,
  untracked,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Observable, Subscription } from 'rxjs';
import { Icon } from '../../design/icon';
import { PwaService } from '../../pwa/pwa.service';
import { RouteDetail } from '../live-map/tracking.models';
import { DriverLocationService } from './driver-location.service';
import { DriverTripsService } from './driver-trips.service';
import { Trip, TripPassenger } from './driver.models';

interface StopGroup {
  stopId: string;
  order: number;
  name: string;
  passengers: TripPassenger[];
}

const STATE_LABELS: Record<string, string> = {
  Pending: 'Pendiente',
  Boarded: 'A bordo',
  Alighted: 'Bajó',
};
/** Tono del chip; sin tono (gris) para quien ya bajó. */
const STATE_TONES: Record<string, string | null> = {
  Pending: 'info',
  Boarded: 'success',
  Alighted: null,
};

/**
 * Pantalla Mi ruta (spec 015): el conductor inicia su viaje, marca quién sube y baja y lo finaliza.
 * Spec 020: sin conexión muestra los últimos datos guardados sin dejar cambiarlos, y puede compartir el GPS del móvil.
 */
@Component({
  selector: 'app-driver-page',
  imports: [Icon, DatePipe],
  providers: [DriverLocationService],
  templateUrl: './driver-page.html',
  styleUrl: './driver-page.scss',
})
export class DriverPage implements OnInit {
  private readonly api = inject(DriverTripsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly pwa = inject(PwaService);
  protected readonly location = inject(DriverLocationService);

  protected readonly routes = signal<RouteDetail[]>([]);
  protected readonly selectedId = signal<string | null>(null);
  protected readonly trip = signal<Trip | null>(null);
  protected readonly loading = signal(true);
  /** Consultando el viaje en curso de la ruta elegida: sin botón de iniciar hasta saberlo. */
  protected readonly loadingTrip = signal(false);
  /** Falló la consulta del viaje en curso: no se sabe si hay viaje, así que se ofrece reintentar. */
  protected readonly tripLoadFailed = signal(false);
  protected readonly busy = signal(false);
  private tripRequest?: Subscription;
  private routesRequest?: Subscription;
  /** Ruta cuya recarga de rutas falló tras un 404: "Reintentar" vuelve a pedir las rutas, no el viaje. */
  private routesRetryFor: string | null = null;
  protected readonly error = signal<string | null>(null);

  /** Sin conexión (spec 020, CA-8): se ven los últimos datos guardados, pero no se pueden registrar cambios. */
  protected readonly offline = computed(() => !this.pwa.online());
  /** Botones del viaje desactivados mientras hay una acción en marcha, se vuelve a consultar el viaje o no hay conexión. */
  protected readonly locked = computed(() => this.busy() || this.loadingTrip() || this.offline());
  protected readonly selected = computed(
    () => this.routes().find((r) => r.id === this.selectedId()) ?? null,
  );
  protected readonly onBoard = computed(
    () => this.trip()?.passengers.filter((p) => p.state === 'Boarded').length ?? 0,
  );

  /** Pasajeros agrupados por parada, en el orden de la ruta. */
  protected readonly groups = computed<StopGroup[]>(() => {
    const trip = this.trip();
    if (!trip) {
      return [];
    }

    const stops = new Map((this.selected()?.stops ?? []).map((s) => [s.id, s.name]));
    const groups = new Map<string, StopGroup>();
    for (const p of [...trip.passengers].sort(
      (a, b) => a.stopOrder - b.stopOrder || a.fullName.localeCompare(b.fullName),
    )) {
      const group = groups.get(p.stopId) ?? {
        stopId: p.stopId,
        order: p.stopOrder,
        name: stops.get(p.stopId) ?? 'Parada',
        passengers: [],
      };
      group.passengers.push(p);
      groups.set(p.stopId, group);
    }
    return [...groups.values()];
  });

  constructor() {
    // Al volver la conexión, el viaje guardado puede estar desfasado: se vuelve a consultar (spec 020, CA-8).
    let wasOffline = this.offline();
    effect(() => {
      const offline = this.offline();
      if (wasOffline && !offline) {
        untracked(() => this.refreshAfterReconnect());
      }
      wasOffline = offline;
    });

    // Se deja de compartir la ubicación al terminar el viaje o cambiar de ruta (spec 020, CA-11).
    effect(() => {
      const tripId = this.trip()?.id ?? null;
      const loadFailed = this.tripLoadFailed();
      untracked(() => {
        // Si solo falló la consulta (red inestable), el viaje sigue en curso: se sigue compartiendo.
        if (
          this.location.sharing() &&
          tripId !== this.sharingTripId &&
          !(tripId === null && loadFailed)
        ) {
          this.location.stop();
        }
      });
    });
  }

  /** Viaje cuya posición se está compartiendo. */
  private sharingTripId: string | null = null;

  ngOnInit(): void {
    this.loadRoutes();
  }

  protected toggleLocation(): void {
    const trip = this.trip();
    if (this.location.sharing() || !trip) {
      this.location.stop();
      this.sharingTripId = null;
      return;
    }

    const routeId = this.selectedId();
    this.sharingTripId = trip.id;
    this.location.start(trip.id, () => {
      // 404: la oficina finalizó el viaje o reasignó la ruta; igual que al registrar (spec 015, CA-6).
      this.sharingTripId = null;
      if (routeId && this.selectedId() === routeId) {
        this.loadingTrip.set(true);
        this.loadRoutes(routeId);
      }
    });
  }

  private refreshAfterReconnect(): void {
    const routeId = this.selectedId();
    if (this.routesRetryFor || this.tripLoadFailed()) {
      this.retry();
    } else if (routeId) {
      this.loadCurrent(routeId);
    } else if (this.routes().length === 0) {
      this.loadRoutes();
    }
  }

  /**
   * Pide las rutas del conductor. Si se indica <paramref name="keepRouteId"/> y sigue siendo suya, se queda en ella;
   * si no, pasa a la primera (o al estado vacío) sin borrar el mensaje de error que explica el cambio.
   */
  private loadRoutes(keepRouteId?: string): void {
    this.routesRequest?.unsubscribe();
    this.routesRequest = this.api
      .myRoutes()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (routes) => {
          this.routes.set(routes);
          this.loading.set(false);
          const keep = keepRouteId ? routes.find((r) => r.id === keepRouteId) : undefined;
          const next = keep ?? routes[0];
          if (!next) {
            this.tripRequest?.unsubscribe();
            this.selectedId.set(null);
            this.trip.set(null);
            this.loadingTrip.set(false);
            return;
          }
          if (keepRouteId === undefined) {
            this.select(next);
          } else {
            this.selectedId.set(next.id);
            if (!keep) {
              this.trip.set(null);
            }
            this.loadCurrent(next.id);
          }
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.loadingTrip.set(false);
          this.error.set(describe(err));
          if (keepRouteId !== undefined) {
            // No se sabe si la ruta sigue siendo suya: se quita el viaje y se ofrece reintentar.
            this.trip.set(null);
            this.tripLoadFailed.set(true);
            this.routesRetryFor = keepRouteId;
          }
        },
      });
  }

  protected select(route: RouteDetail): void {
    // Una recarga de rutas pendiente (tras un 404) ya no debe mover al conductor de la ruta que ha elegido.
    this.routesRequest?.unsubscribe();
    this.routesRetryFor = null;
    // Otra ruta, otro viaje: se deja de compartir la ubicación del anterior (spec 020, CA-11).
    this.location.stop();
    this.sharingTripId = null;
    this.selectedId.set(route.id);
    this.trip.set(null);
    this.error.set(null);
    this.loadCurrent(route.id);
  }

  protected start(): void {
    const route = this.selected();
    if (route) {
      // 409: otro (la oficina u otro dispositivo) ya inició el viaje; se muestra ese sin dejar el aviso de error.
      this.run(this.api.start(route.id), [409], { clearError: true });
    }
  }

  protected record(passenger: TripPassenger, kind: 'Boarded' | 'Alighted'): void {
    const trip = this.trip();
    if (trip) {
      this.run(this.api.record(trip.id, passenger.passengerId, kind), [404, 409]);
    }
  }

  protected finish(): void {
    const trip = this.trip();
    if (trip) {
      // 404/409: la oficina lo finalizó o reasignó la ruta; se vuelve a consultar el viaje en curso.
      this.run(this.api.finish(trip.id), [404, 409]);
    }
  }

  protected retry(): void {
    const routeId = this.selectedId();
    if (this.routesRetryFor) {
      const keep = this.routesRetryFor;
      this.routesRetryFor = null;
      this.error.set(null);
      this.tripLoadFailed.set(false);
      this.loadingTrip.set(true);
      this.loadRoutes(keep);
    } else if (routeId) {
      this.error.set(null);
      this.loadCurrent(routeId);
    }
  }

  protected stateLabel(state: string): string {
    return STATE_LABELS[state] ?? state;
  }

  protected stateTone(state: string): string | null {
    return Object.hasOwn(STATE_TONES, state) ? STATE_TONES[state] : 'info';
  }

  /** Pide el viaje en curso; una respuesta de una ruta que ya no está elegida se descarta. */
  private loadCurrent(routeId: string, options: { clearError?: boolean } = {}): void {
    this.tripRequest?.unsubscribe();
    this.loadingTrip.set(true);
    this.tripLoadFailed.set(false);
    this.tripRequest = this.api
      .currentTrip(routeId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (trip) => {
          if (this.selectedId() === routeId) {
            this.trip.set(trip);
            this.loadingTrip.set(false);
            if (options.clearError) {
              this.error.set(null);
            }
          }
        },
        error: (err: unknown) => {
          if (this.selectedId() === routeId) {
            this.trip.set(null);
            this.error.set(describe(err));
            this.tripLoadFailed.set(true);
            this.loadingTrip.set(false);
          }
        },
      });
  }

  /** Lanza una acción del viaje. Si falla con uno de <paramref name="reloadOn"/>, vuelve a consultar el viaje en curso. */
  private run(
    call: Observable<Trip>,
    reloadOn: number[] = [],
    options: { clearError?: boolean } = {},
  ): void {
    const routeId = this.selectedId();
    this.busy.set(true);
    this.error.set(null);
    call.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (trip) => {
        if (this.selectedId() === routeId) {
          this.trip.set(trip.status === 'InProgress' ? trip : null);
        }
        this.busy.set(false);
      },
      error: (err: unknown) => {
        this.busy.set(false);
        if (this.selectedId() !== routeId || !routeId) {
          return;
        }
        this.error.set(describe(err));
        if (!(err instanceof HttpErrorResponse) || !reloadOn.includes(err.status)) {
          return;
        }
        if (err.status === 404) {
          // La ruta o el viaje ya no son suyos: se vuelven a pedir sus rutas antes de ofrecer nada.
          this.loadingTrip.set(true);
          this.loadRoutes(routeId);
        } else {
          this.loadCurrent(routeId, options);
        }
      },
    });
  }
}

function describe(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    const detail = (err.error as { detail?: string } | null)?.detail;
    if (detail) {
      return detail;
    }
    if (err.status === 404) {
      return 'La ruta o el viaje ya no están asignados a ti.';
    }
    if (err.status === 401 || err.status === 403) {
      return 'No tienes permiso para esta pantalla. Inicia sesión como conductor.';
    }
    if (err.status !== 0) {
      return 'La API ha respondido con un error. Inténtalo de nuevo en unos segundos.';
    }
  }
  return 'No se ha podido contactar con la API. Inténtalo de nuevo.';
}
