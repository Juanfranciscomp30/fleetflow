import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of, Subscription } from 'rxjs';
import { Icon } from '../../design/icon';
import { CompanyUser, RouteSummary, VehicleOption } from './route-admin.models';
import { RouteAdminService } from './route-admin.service';

/** Pantalla Rutas: listado de rutas de la empresa con su vehículo y conductor (spec 016, CA-1). */
@Component({
  selector: 'app-routes-page',
  imports: [RouterLink, Icon],
  templateUrl: './routes-page.html',
  styleUrl: './routes-page.scss',
})
export class RoutesPage implements OnInit {
  private readonly api = inject(RouteAdminService);
  private readonly destroyRef = inject(DestroyRef);
  private listing?: Subscription;

  protected readonly routes = signal<RouteSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly error = signal<string | null>(null);
  private readonly vehicles = signal<VehicleOption[]>([]);
  private readonly drivers = signal<CompanyUser[]>([]);

  /** Matrícula y nombre por Id; si no se pudieron cargar, el listado se muestra igual sin ellos. */
  protected readonly plateOf = computed(() => new Map(this.vehicles().map((v) => [v.id, v.plate])));
  protected readonly driverOf = computed(
    () => new Map(this.drivers().map((d) => [d.id, d.fullName])),
  );

  ngOnInit(): void {
    this.load();
  }

  /** Vehículos y conductores para las etiquetas; si fallan, el listado se muestra igual. */
  private loadLookups(): void {
    this.api
      .vehicles()
      .pipe(
        catchError(() => of([])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((v) => this.vehicles.set(v));
    this.api
      .drivers()
      .pipe(
        catchError(() => of([])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((d) => this.drivers.set(d));
  }

  protected load(): void {
    // "Reintentar" vuelve a pedir también vehículos y conductores (pudieron fallar con el listado).
    this.loadLookups();
    this.loading.set(true);
    this.failed.set(false);
    this.error.set(null);
    this.listing?.unsubscribe();
    this.listing = this.api
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (routes) => {
          this.routes.set(routes);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.error.set(describeLoadError(err));
          this.failed.set(true);
          this.loading.set(false);
        },
      });
  }
}

function describeLoadError(err: unknown): string {
  if (err instanceof HttpErrorResponse && (err.status === 401 || err.status === 403)) {
    return 'No tienes permiso para ver las rutas. Inicia sesión como admin u oficina.';
  }
  return 'No se han podido cargar las rutas. Revisa la conexión y vuelve a intentarlo.';
}
