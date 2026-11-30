import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { Icon } from '../../design/icon';
import { RouteDetail } from '../live-map/tracking.models';
import { DriverTripsService } from './driver-trips.service';
import { Trip, TripPassenger } from './driver.models';

interface StopGroup {
  order: number;
  name: string;
  passengers: TripPassenger[];
}

const STATE_LABELS: Record<string, string> = { Pending: 'Pendiente', Boarded: 'A bordo', Alighted: 'Bajó' };
/** Tono del chip; sin tono (gris) para quien ya bajó. */
const STATE_TONES: Record<string, string | null> = { Pending: 'info', Boarded: 'success', Alighted: null };

/** Pantalla Mi ruta (spec 015): el conductor inicia su viaje, marca quién sube y baja y lo finaliza. */
@Component({
  selector: 'app-driver-page',
  imports: [Icon],
  templateUrl: './driver-page.html',
  styleUrl: './driver-page.scss',
})
export class DriverPage implements OnInit {
  private readonly api = inject(DriverTripsService);

  protected readonly routes = signal<RouteDetail[]>([]);
  protected readonly selectedId = signal<string | null>(null);
  protected readonly trip = signal<Trip | null>(null);
  protected readonly loading = signal(true);
  /** Consultando el viaje en curso de la ruta elegida: sin botón de iniciar hasta saberlo. */
  protected readonly loadingTrip = signal(false);
  protected readonly busy = signal(false);
  private tripRequest?: Subscription;
  protected readonly error = signal<string | null>(null);

  protected readonly selected = computed(() => this.routes().find((r) => r.id === this.selectedId()) ?? null);
  protected readonly onBoard = computed(() => this.trip()?.passengers.filter((p) => p.state === 'Boarded').length ?? 0);

  /** Pasajeros agrupados por parada, en el orden de la ruta. */
  protected readonly groups = computed<StopGroup[]>(() => {
    const trip = this.trip();
    if (!trip) {
      return [];
    }

    const stops = new Map((this.selected()?.stops ?? []).map((s) => [s.id, s.name]));
    const groups = new Map<string, StopGroup>();
    for (const p of [...trip.passengers].sort((a, b) => a.stopOrder - b.stopOrder || a.fullName.localeCompare(b.fullName))) {
      const group = groups.get(p.stopId) ?? { order: p.stopOrder, name: stops.get(p.stopId) ?? 'Parada', passengers: [] };
      group.passengers.push(p);
      groups.set(p.stopId, group);
    }
    return [...groups.values()];
  });

  ngOnInit(): void {
    this.api.myRoutes().subscribe({
      next: (routes) => {
        this.routes.set(routes);
        this.loading.set(false);
        if (routes.length > 0) {
          this.select(routes[0]);
        }
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.error.set(describe(err));
      },
    });
  }

  protected select(route: RouteDetail): void {
    this.selectedId.set(route.id);
    this.trip.set(null);
    this.error.set(null);
    this.loadCurrent(route.id);
  }

  protected start(): void {
    const route = this.selected();
    if (route) {
      // 409: otro (la oficina u otro dispositivo) ya inició el viaje; se muestra ese.
      this.run(this.api.start(route.id), (err) => err instanceof HttpErrorResponse && err.status === 409 && this.loadCurrent(route.id));
    }
  }

  protected record(passenger: TripPassenger, kind: 'Boarded' | 'Alighted'): void {
    const trip = this.trip();
    if (trip) {
      this.run(this.api.record(trip.id, passenger.passengerId, kind));
    }
  }

  protected finish(): void {
    const trip = this.trip();
    if (trip) {
      this.run(this.api.finish(trip.id));
    }
  }

  protected stateLabel(state: string): string {
    return STATE_LABELS[state] ?? state;
  }

  protected stateTone(state: string): string | null {
    return state in STATE_TONES ? STATE_TONES[state] : 'info';
  }

  /** Pide el viaje en curso; una respuesta de una ruta que ya no está elegida se descarta. */
  private loadCurrent(routeId: string): true {
    this.tripRequest?.unsubscribe();
    this.loadingTrip.set(true);
    this.tripRequest = this.api.currentTrip(routeId).subscribe({
      next: (trip) => {
        if (this.selectedId() === routeId) {
          this.trip.set(trip);
          this.loadingTrip.set(false);
        }
      },
      error: (err: unknown) => {
        if (this.selectedId() === routeId) {
          this.error.set(describe(err));
          this.loadingTrip.set(false);
        }
      },
    });
    return true;
  }

  private run(call: Observable<Trip>, onError?: (err: unknown) => unknown): void {
    const routeId = this.selectedId();
    this.busy.set(true);
    this.error.set(null);
    call.subscribe({
      next: (trip) => {
        if (this.selectedId() === routeId) {
          this.trip.set(trip.status === 'InProgress' ? trip : null);
        }
        this.busy.set(false);
      },
      error: (err: unknown) => {
        this.error.set(describe(err));
        this.busy.set(false);
        onError?.(err);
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
