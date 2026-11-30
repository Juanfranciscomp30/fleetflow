import { HttpErrorResponse } from '@angular/common/http';
import { AfterViewInit, Component, computed, DestroyRef, ElementRef, inject, InjectionToken, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin, interval, Observable, Subscription } from 'rxjs';
import { MapView } from './map-view';
import { ActiveTrip, RouteSummary, TripPosition, VehicleMarker } from './tracking.models';
import { TrackingService } from './tracking.service';
import { TripsService } from './trips.service';

/** Cada cuánto se recargan los viajes en curso. Se sustituye en los tests. */
export const LIVE_MAP_REFRESH = new InjectionToken<Observable<unknown>>('LIVE_MAP_REFRESH', {
  providedIn: 'root',
  factory: () => interval(30_000),
});

/** Pantalla Mapa: viajes en curso en tiempo real y panel para iniciarlos o finalizarlos (spec 007, CA-7 y CA-8). */
@Component({
  selector: 'app-live-map-page',
  templateUrl: './live-map-page.html',
  styleUrl: './live-map-page.scss',
  providers: [MapView],
})
export class LiveMapPage implements AfterViewInit {
  private readonly trips = inject(TripsService);
  private readonly tracking = inject(TrackingService);
  private readonly map = inject(MapView);
  private readonly refresh = inject(LIVE_MAP_REFRESH);
  private readonly destroyRef = inject(DestroyRef);
  private readonly mapElement = viewChild.required<ElementRef<HTMLElement>>('map');

  /** Rutas ya pedidas (o pintadas) en el mapa: se piden una sola vez. */
  private readonly requestedRoutes = new Set<string>();
  /** Viajes que esta página sabe finalizados: sus posiciones tardías se ignoran. */
  private readonly finishedTrips = new Set<string>();
  private loadSubscription: Subscription | null = null;
  /** Orden en que se vio cada viaje por SignalR, para no quitarlo con una recarga pedida antes. */
  private readonly seenAt = new Map<string, number>();
  private tick = 0;

  protected readonly routes = signal<RouteSummary[]>([]);
  /** Viajes en curso por id, con su última posición. */
  protected readonly active = signal<Record<string, ActiveMarker>>({});
  /** Error de la última acción (iniciar o finalizar): lo borra la siguiente acción, no las recargas. */
  private readonly actionError = signal<string | null>(null);
  /** Error de la última recarga: lo borra la siguiente recarga correcta. */
  private readonly loadError = signal<string | null>(null);
  protected readonly error = computed(() => this.actionError() ?? this.loadError());
  /** Rutas cuya acción ya respondió y que siguen ocupadas hasta que termine la recarga que trae su estado. */
  private readonly releaseOnLoad = new Set<string>();
  protected readonly live = computed(() => this.tracking.state() === 'connected');
  protected readonly disconnected = computed(() => this.tracking.state() === 'disconnected');
  protected readonly connecting = computed(() => this.tracking.state() === 'connecting' || this.tracking.state() === 'reconnecting');
  /** Rutas con una acción esperando respuesta. */
  protected readonly busy = signal<ReadonlySet<string>>(new Set());

  protected readonly activeByRoute = computed(() => {
    const byRoute: Record<string, string> = {};
    for (const trip of Object.values(this.active())) {
      byRoute[trip.routeId] = trip.tripId;
    }
    return byRoute;
  });

  protected readonly activeCount = computed(() => Object.keys(this.active()).length);

  ngAfterViewInit(): void {
    this.map.init(this.mapElement().nativeElement);
    this.destroyRef.onDestroy(() => {
      this.loadSubscription?.unsubscribe();
      this.map.destroy();
      void this.tracking.disconnect();
    });

    this.tracking.positions$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((position) => this.onPosition(position));
    this.refresh.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.load());
    this.tracking.reconnected$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.load());
    this.tracking.connect().catch(() => undefined);
    this.load();
  }

  protected reconnect(): void {
    // Tras reconectar se recarga: durante el corte se han podido perder posiciones o viajes finalizados.
    this.tracking.connect().then(
      () => this.load(),
      () => undefined,
    );
  }

  protected isBusy(routeId: string): boolean {
    return this.busy().has(routeId);
  }

  protected load(): void {
    this.loadSubscription?.unsubscribe();
    const requestedAt = this.tick;
    this.loadSubscription = forkJoin({ routes: this.trips.routes(), active: this.trips.activeTrips() }).subscribe({
      next: ({ routes, active }) => {
        this.loadError.set(null);
        this.releaseBusy();
        this.routes.set(routes);
        const previous = this.active();
        const next: Record<string, ActiveMarker> = {};
        for (const trip of active) {
          this.finishedTrips.delete(trip.id);
          this.seenAt.delete(trip.id);
          next[trip.id] = { ...toMarker(trip), ...keptFrom(previous[trip.id], trip) };
          this.showTrip(next[trip.id]);
        }

        for (const old of Object.values(previous).filter((trip) => !next[trip.tripId])) {
          if ((this.seenAt.get(old.tripId) ?? 0) > requestedAt) {
            // Llegó por SignalR después de pedir la recarga: la respuesta aún no lo conocía.
            next[old.tripId] = old;
            continue;
          }
          this.markFinished(old.tripId);
          this.map.removeVehicle(old.tripId);
        }

        const routesInUse = new Set(Object.values(next).map((trip) => trip.routeId));
        for (const routeId of [...this.requestedRoutes].filter((id) => !routesInUse.has(id))) {
          this.requestedRoutes.delete(routeId);
          this.map.removeRoute(routeId);
        }

        this.active.set(next);
      },
      error: (err: unknown) => {
        this.loadError.set(describe(err));
        this.releaseBusy();
      },
    });
  }

  protected start(route: RouteSummary): void {
    this.run(route.id, this.trips.startTrip(route.id));
  }

  protected finish(route: RouteSummary): void {
    const tripId = this.activeByRoute()[route.id];
    if (tripId) {
      this.run(route.id, this.trips.finishTrip(tripId));
    }
  }

  private run(routeId: string, action: Observable<unknown>): void {
    this.setBusy(routeId, true);
    this.actionError.set(null);
    action.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: () => this.reloadThenRelease(routeId),
      error: (err: unknown) => {
        this.actionError.set(describe(err));
        // Otro usuario pudo iniciar o finalizar el viaje: se recarga el panel sin perder el mensaje.
        this.reloadThenRelease(routeId);
      },
    });
  }

  /** El botón sigue desactivado hasta que la recarga trae el estado nuevo, para no repetir la acción (409). */
  private reloadThenRelease(routeId: string): void {
    this.releaseOnLoad.add(routeId);
    this.load();
  }

  private releaseBusy(): void {
    for (const routeId of this.releaseOnLoad) {
      this.setBusy(routeId, false);
    }
    this.releaseOnLoad.clear();
  }

  private setBusy(routeId: string, busy: boolean): void {
    this.busy.update((current) => {
      const next = new Set(current);
      if (busy) {
        next.add(routeId);
      } else {
        next.delete(routeId);
      }
      return next;
    });
  }

  private markFinished(tripId: string): void {
    this.seenAt.delete(tripId);
    this.finishedTrips.add(tripId);
    if (this.finishedTrips.size > MAX_FINISHED) {
      this.finishedTrips.delete(this.finishedTrips.values().next().value!);
    }
  }

  private onPosition(position: TripPosition): void {
    if (this.finishedTrips.has(position.tripId)) {
      return;
    }

    if (!this.active()[position.tripId]) {
      this.seenAt.set(position.tripId, ++this.tick);
    }

    const marker: ActiveMarker = {
      tripId: position.tripId,
      routeId: position.routeId,
      routeName: position.routeName,
      latitude: position.latitude,
      longitude: position.longitude,
      passengersOnBoard: position.passengersOnBoard,
      nextStopName: position.nextStopName,
    };
    this.active.update((trips) => ({ ...trips, [position.tripId]: marker }));
    this.showTrip(marker);
  }

  private showTrip(trip: ActiveMarker): void {
    if (Number.isFinite(trip.latitude) && Number.isFinite(trip.longitude)) {
      this.map.upsertVehicle(trip);
    }

    if (this.requestedRoutes.has(trip.routeId)) {
      return;
    }

    this.requestedRoutes.add(trip.routeId);
    this.trips.route(trip.routeId).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (route) => {
        if (this.requestedRoutes.has(route.id)) {
          this.map.drawRoute(route.id, route.stops);
        }
      },
      // Si falla, se vuelve a pedir con la siguiente posición o recarga.
      error: () => this.requestedRoutes.delete(trip.routeId),
    });
  }
}

type ActiveMarker = VehicleMarker & { routeId: string };

/** Viajes finalizados que se recuerdan para ignorar sus posiciones tardías. */
const MAX_FINISHED = 200;

function toMarker(trip: ActiveTrip): ActiveMarker {
  return {
    tripId: trip.id,
    routeId: trip.routeId,
    routeName: trip.routeName,
    latitude: trip.latitude ?? Number.NaN,
    longitude: trip.longitude ?? Number.NaN,
    passengersOnBoard: trip.passengersOnBoard,
    nextStopName: undefined,
  };
}

/**
 * Lo que la API no sabe y sí llegó por SignalR: la siguiente parada y, si la API aún no tiene posición, la última recibida.
 */
function keptFrom(previous: ActiveMarker | undefined, trip: ActiveTrip): Partial<ActiveMarker> {
  if (!previous) {
    return {};
  }

  const kept: Partial<ActiveMarker> = { nextStopName: previous.nextStopName };
  if (trip.latitude === null) {
    kept.latitude = previous.latitude;
    kept.longitude = previous.longitude;
  }
  return kept;
}

function describe(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 401 || err.status === 403) {
      return 'No tienes permiso para ver el mapa. Inicia sesión como admin u oficina.';
    }
    if (err.status === 409) {
      return 'La ruta ya tiene un viaje en curso o el viaje ya estaba finalizado.';
    }
  }
  return 'No se ha podido contactar con la API. Inténtalo de nuevo.';
}
