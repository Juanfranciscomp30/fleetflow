import { HttpErrorResponse } from '@angular/common/http';
import { AfterViewInit, Component, computed, DestroyRef, ElementRef, inject, InjectionToken, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { forkJoin, NEVER, Observable } from 'rxjs';
import { MapView } from './map-view';
import { ActiveTrip, RouteSummary, TripPosition, VehicleMarker } from './tracking.models';
import { TrackingService } from './tracking.service';
import { TripsService } from './trips.service';

/** Cada cuánto se recargan los viajes en curso. Se sustituye en los tests. */
export const LIVE_MAP_REFRESH = new InjectionToken<Observable<unknown>>('LIVE_MAP_REFRESH', {
  providedIn: 'root',
  factory: () => NEVER,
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
  private readonly destroyRef = inject(DestroyRef);
  private readonly mapElement = viewChild.required<ElementRef<HTMLElement>>('map');

  protected readonly routes = signal<RouteSummary[]>([]);
  /** Viajes en curso por id, con su última posición. */
  protected readonly active = signal<Record<string, VehicleMarker & { routeId: string }>>({});
  protected readonly error = signal<string | null>(null);
  protected readonly live = signal(false);
  protected readonly busy = signal<string | null>(null);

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
      this.map.destroy();
      void this.tracking.disconnect();
    });

    this.tracking.positions$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((position) => this.onPosition(position));
    this.tracking.connect().then(
      () => this.live.set(true),
      () => this.live.set(false),
    );
    this.load();
  }

  protected load(): void {
    this.error.set(null);
    forkJoin({ routes: this.trips.routes(), active: this.trips.activeTrips() }).subscribe({
      next: ({ routes, active }) => {
        this.routes.set(routes);
        const previous = this.active();
        const next: Record<string, VehicleMarker & { routeId: string }> = {};
        for (const trip of active) {
          next[trip.id] = { ...toMarker(trip), ...positionOf(previous[trip.id], trip) };
          this.showTrip(next[trip.id]);
        }

        for (const id of Object.keys(previous).filter((id) => !next[id])) {
          this.map.removeVehicle(id);
        }

        this.active.set(next);
      },
      error: (err: unknown) => this.error.set(describe(err)),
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

  private run(routeId: string, action: ReturnType<TripsService['startTrip']>): void {
    this.busy.set(routeId);
    this.error.set(null);
    action.subscribe({
      next: () => {
        this.busy.set(null);
        this.load();
      },
      error: (err: unknown) => {
        this.busy.set(null);
        this.error.set(describe(err));
      },
    });
  }

  private onPosition(position: TripPosition): void {
    const marker: VehicleMarker & { routeId: string } = {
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

  private showTrip(trip: VehicleMarker & { routeId: string }): void {
    if (Number.isFinite(trip.latitude) && Number.isFinite(trip.longitude)) {
      this.map.upsertVehicle(trip);
    }

    this.trips.route(trip.routeId).subscribe({
      next: (route) => this.map.drawRoute(route.id, route.stops),
      error: () => undefined,
    });
  }
}

function toMarker(trip: ActiveTrip): VehicleMarker & { routeId: string } {
  return {
    tripId: trip.id,
    routeId: trip.routeId,
    routeName: trip.routeName,
    latitude: trip.latitude ?? Number.NaN,
    longitude: trip.longitude ?? Number.NaN,
    passengersOnBoard: trip.passengersOnBoard,
    nextStopName: null,
  };
}

/** Si el viaje aún no tiene posición en la API pero ya llegó una por SignalR, se conserva la de SignalR. */
function positionOf(previous: VehicleMarker | undefined, trip: ActiveTrip): Partial<VehicleMarker> {
  return trip.latitude === null && previous ? { latitude: previous.latitude, longitude: previous.longitude } : {};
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
