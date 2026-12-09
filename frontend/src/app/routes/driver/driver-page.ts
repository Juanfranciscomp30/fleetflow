import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  InjectionToken,
  OnInit,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { interval, Observable, Subscription } from 'rxjs';
import { Icon } from '../../design/icon';
import { PwaService } from '../../pwa/pwa.service';
import { RouteDetail } from '../live-map/tracking.models';
import { DriverLocationService } from './driver-location.service';
import { DriverMap, StopPickups } from './driver-map';
import { DriverTripsService } from './driver-trips.service';
import {
  INSPECTION_ITEMS,
  INSPECTION_NOTE_MAX,
  InspectionItem,
  Trip,
  TripPassenger,
} from './driver.models';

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

/** Cada cuánto se vuelve a pedir el viaje en curso para el mapa en tiempo real (spec 027, CA-5). Se sustituye en los tests. */
export const DRIVER_REFRESH = new InjectionToken<Observable<unknown>>('DRIVER_REFRESH', {
  providedIn: 'root',
  factory: () => interval(10_000),
});

/** Vueltas fallidas seguidas tras las que se avisa de que el mapa no está al día. */
const POLL_FAILURES_NOTICE = 3;

/**
 * Pantalla Mi ruta (spec 015): el conductor inicia su viaje, marca quién sube y baja y lo finaliza.
 * Spec 020: sin conexión muestra los últimos datos guardados sin dejar cambiarlos, y puede compartir el GPS del móvil.
 * Spec 027: mapa con la ruta, quién se recoge en cada parada y el autobús, actualizado cada 10 s.
 */
@Component({
  selector: 'app-driver-page',
  imports: [Icon, DatePipe],
  providers: [DriverLocationService, DriverMap],
  templateUrl: './driver-page.html',
  styleUrl: './driver-page.scss',
})
export class DriverPage implements OnInit {
  private readonly api = inject(DriverTripsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly pwa = inject(PwaService);
  protected readonly location = inject(DriverLocationService);
  private readonly map = inject(DriverMap);
  private readonly refresh = inject(DRIVER_REFRESH);
  private readonly mapElement = viewChild<ElementRef<HTMLElement>>('map');
  /** Consulta periódica del viaje (spec 027): una acción o una consulta normal la cancelan para no pisar su respuesta. */
  private pollRequest?: Subscription;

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

  /** Spec 023: revisión de salida abierta (tras pulsar "Iniciar viaje") con el estado de cada punto. */
  protected readonly inspection = signal<InspectionItem[] | null>(null);
  protected readonly inspectionLabels = new Map(INSPECTION_ITEMS.map((i) => [i.key, i.label]));
  protected readonly noteMax = INSPECTION_NOTE_MAX;
  /** Todos los fallos llevan nota: se puede confirmar. */
  protected readonly inspectionValid = computed(() =>
    (this.inspection() ?? []).every(
      (i) =>
        i.ok ||
        ((i.note ?? '').trim().length > 0 && (i.note ?? '').trim().length <= INSPECTION_NOTE_MAX),
    ),
  );
  /** Tras salir con fallos: "Se ha avisado al taller". */
  protected readonly workshopNotified = signal(false);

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

  /** Pasajeros pendientes de recoger por parada (spec 027, CA-3). */
  protected readonly pickups = computed<StopPickups[]>(() =>
    this.groups().map((g) => ({
      stopId: g.stopId,
      names: g.passengers.filter((p) => p.state === 'Pending').map((p) => p.fullName),
    })),
  );

  /** Vueltas seguidas sin poder actualizar el viaje (spec 027, CA-5). */
  private readonly pollFailures = signal(0);
  protected readonly stale = computed(
    () => !!this.trip() && this.pollFailures() >= POLL_FAILURES_NOTICE,
  );

  /** Aún no se conoce la posición del autobús (viaje recién iniciado o sin GPS). */
  protected readonly waitingPosition = computed(() => {
    const trip = this.trip();
    return !!trip && (trip.latitude == null || trip.longitude == null);
  });

  constructor() {
    // Mapa de la ruta (spec 027): se repinta al cambiar la ruta, el viaje o su posición.
    effect(() => {
      const element = this.mapElement()?.nativeElement;
      const route = this.selected();
      const trip = this.trip();
      const pickups = this.pickups();
      untracked(() => {
        if (!element || !route) {
          this.map.destroy();
          return;
        }
        this.map.attach(element);
        this.map.showRoute(route.id, route.stops, pickups);
        this.map.setBus(
          trip && trip.latitude != null && trip.longitude != null
            ? { latitude: trip.latitude, longitude: trip.longitude }
            : null,
        );
      });
    });
    inject(DestroyRef).onDestroy(() => this.map.destroy());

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
    this.refresh.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.poll());
  }

  /**
   * Tiempo real (spec 027, CA-5): vuelve a pedir el viaje en curso para traer la posición y los pasajeros.
   * No pide nada sin viaje, sin conexión, con una acción en marcha o con otra consulta pendiente. Si falla, lo intenta en la siguiente vuelta.
   */
  private poll(): void {
    const routeId = this.selectedId();
    if (
      !routeId ||
      !this.trip() ||
      this.locked() ||
      this.tripLoadFailed() ||
      (this.pollRequest && !this.pollRequest.closed)
    ) {
      return;
    }

    this.pollRequest = this.api
      .currentTrip(routeId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (trip) => {
          this.pollFailures.set(0);
          if (this.selectedId() === routeId && !this.locked()) {
            this.trip.set(trip);
          }
        },
        // Un fallo suelto se reintenta en la siguiente vuelta; si se repite (o caduca la sesión) se avisa.
        error: (err: unknown) =>
          this.pollFailures.update((n) =>
            err instanceof HttpErrorResponse && (err.status === 401 || err.status === 403)
              ? Math.max(n + 1, POLL_FAILURES_NOTICE)
              : n + 1,
          ),
      });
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
    this.pollRequest?.unsubscribe();
    this.pollFailures.set(0);
    this.selectedId.set(route.id);
    this.trip.set(null);
    this.inspection.set(null);
    this.workshopNotified.set(false);
    this.error.set(null);
    this.loadCurrent(route.id);
  }

  /** "Iniciar viaje" abre la revisión de salida con los 8 puntos en OK (spec 023). */
  protected start(): void {
    this.workshopNotified.set(false);
    this.inspection.set(INSPECTION_ITEMS.map((i) => ({ key: i.key, ok: true })));
  }

  protected cancelInspection(): void {
    this.inspection.set(null);
  }

  protected setOk(key: string, ok: boolean): void {
    this.inspection.update(
      (items) =>
        items?.map((i) =>
          i.key === key ? { key, ok, ...(ok ? {} : { note: i.note ?? '' }) } : i,
        ) ?? null,
    );
  }

  protected setNote(key: string, note: string): void {
    this.inspection.update(
      (items) => items?.map((i) => (i.key === key ? { ...i, note } : i)) ?? null,
    );
  }

  /** "Confirmar y salir": inicia el viaje con la revisión. Con fallos, Routes avisa al taller (incidencia por Outbox). */
  protected confirmInspection(): void {
    const route = this.selected();
    const items = this.inspection();
    if (!route || !items || !this.inspectionValid()) {
      return;
    }

    const payload = {
      items: items.map((i) =>
        i.ok ? { key: i.key, ok: true } : { key: i.key, ok: false, note: (i.note ?? '').trim() },
      ),
    };
    const failed = payload.items.some((i) => !i.ok);
    // La revisión se mantiene hasta que el viaje arranca: si falla la petición, no hay que volver a escribir las notas.
    // 409: otro (la oficina u otro dispositivo) ya inició el viaje; se muestra ese sin dejar el aviso de error.
    this.run(this.api.start(route.id, payload), [409], { clearError: true }, () => {
      this.inspection.set(null);
      this.workshopNotified.set(failed);
    });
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
      this.workshopNotified.set(false);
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
    this.pollRequest?.unsubscribe();
    this.loadingTrip.set(true);
    this.tripLoadFailed.set(false);
    this.tripRequest = this.api
      .currentTrip(routeId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (trip) => {
          if (this.selectedId() === routeId) {
            this.trip.set(trip);
            if (trip) {
              // Ya hay un viaje en curso (por ejemplo, otro lo inició): la revisión abierta ya no sirve.
              this.inspection.set(null);
            }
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
    onSuccess?: () => void,
  ): void {
    const routeId = this.selectedId();
    this.pollRequest?.unsubscribe();
    this.busy.set(true);
    this.error.set(null);
    call.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (trip) => {
        if (this.selectedId() === routeId) {
          this.trip.set(trip.status === 'InProgress' ? trip : null);
          onSuccess?.();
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
        // Spec 028: el autocar tiene documentos caducados. No hay otro viaje que mostrar: recargar borraría el motivo.
        if ((err.error as { title?: string } | null)?.title === EXPIRED_DOCUMENTS) {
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

/** Título del 409 de la API cuando el autocar tiene documentos caducados (spec 028). */
const EXPIRED_DOCUMENTS = 'Documentación caducada';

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
