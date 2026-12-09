import { HttpErrorResponse } from '@angular/common/http';
import {
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  OnInit,
  signal,
  untracked,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, Observable, of, Subscription } from 'rxjs';
import { Icon } from '../../design/icon';
import { ToastService } from '../../design/toast.service';
import { ComplianceDocumentType, DOCUMENT_TYPES } from '../../fleet/documents/compliance-document';
import {
  CompanyUser,
  ExpiredVehicleDocument,
  Passenger,
  RouteDetail,
  SaveRoute,
  VehicleOption,
} from './route-admin.models';
import { RouteAdminService } from './route-admin.service';
import { StopsMap } from './stops-map';

/** Parada en edición. `key` identifica la fila en pantalla; `id` solo lo tienen las paradas ya guardadas. */
interface EditableStop {
  key: number;
  id?: string;
  name: string;
  latitude: number;
  longitude: number;
  /** "HH:mm" o null. */
  scheduledTime: string | null;
  /** Hora tal como vino de la API ("HH:mm:ss"): si no se toca, se devuelve igual para no perder los segundos. */
  originalTime?: string | null;
}

const MAX_NAME = 100;
const MIN_STOPS = 2;
const MAX_STOPS = 50;

/** Editor de una ruta: paradas en el mapa, vehículo y conductor, pasajeros y baja (spec 016, CA-2 a CA-6). */
@Component({
  selector: 'app-route-editor-page',
  imports: [RouterLink, Icon],
  templateUrl: './route-editor-page.html',
  styleUrl: './route-editor-page.scss',
  providers: [StopsMap],
})
export class RouteEditorPage implements OnInit {
  private readonly api = inject(RouteAdminService);
  private readonly router = inject(Router);
  private readonly map = inject(StopsMap);
  private readonly destroyRef = inject(DestroyRef);
  private readonly toast = inject(ToastService);
  /** El mapa solo existe mientras se muestra el editor (no si falla la carga). */
  private readonly mapElement = viewChild<ElementRef<HTMLElement>>('map');
  private mapReady = false;
  private nextKey = 1;
  /** Número del siguiente nombre provisional ("Parada N"): no se repite aunque se quiten paradas. */
  private nextStopNumber = 1;
  private routeRequest?: Subscription;
  private passengersRequest?: Subscription;
  private accessibilityRequest?: Subscription;
  /** Pasajeros apuntados o quitados mientras se recargaba la lista: se aplican sobre la lista nueva. */
  private readonly addedDuringLoad = new Map<string, Passenger>();
  private readonly removedDuringLoad = new Set<string>();

  /** Id de la ruta; null mientras es nueva. */
  protected readonly routeId = signal<string | null>(
    inject(ActivatedRoute).snapshot.paramMap.get('id'),
  );
  private readonly version = signal<number | undefined>(undefined);
  protected readonly loading = signal(false);
  protected readonly loadFailed = signal(false);
  protected readonly busy = signal(false);
  /** Guardando nombre y paradas: solo esto bloquea la edición de paradas (apuntar o asignar no). */
  protected readonly saving = signal(false);
  protected readonly passengersFailed = signal(false);
  /** Vehículo y conductor que tiene la ruta en la API, para no perderlos en el selector si no se cargó la lista. */
  private readonly assignedVehicleId = signal('');
  private readonly assignedDriverId = signal('');
  protected readonly error = signal<string | null>(null);
  /** Tras un 409 al guardar se ofrece recargar la ruta (otra persona pudo cambiarla). */
  protected readonly canReload = signal(false);
  protected readonly confirmingDelete = signal(false);

  protected readonly name = signal('');
  protected readonly stops = signal<EditableStop[]>([]);
  /** Paradas guardadas (con Id): las únicas a las que se puede apuntar un pasajero. */
  protected readonly savedStops = signal<{ id: string; order: number; name: string }[]>([]);

  protected readonly vehicles = signal<VehicleOption[]>([]);
  protected readonly drivers = signal<CompanyUser[]>([]);
  protected readonly vehicleId = signal('');
  protected readonly driverId = signal('');

  protected readonly passengers = signal<Passenger[]>([]);
  protected readonly passengerName = signal('');
  protected readonly passengerStop = signal('');
  /** Spec 026: el pasajero que se apunta necesita plaza de silla de ruedas. */
  protected readonly passengerWheelchair = signal(false);
  /** Spec 026: el vehículo asignado no tiene plazas de silla suficientes. */
  protected readonly accessibilityWarning = signal(false);

  /** Mientras carga o se guarda, la respuesta sustituirá nombre y paradas: no se dejan editar. */
  protected readonly editLocked = computed(() => this.loading() || this.saving());

  /** Hay versión con la que guardar: la ruta es nueva o ya se cargó. Sin ella la API no detecta ediciones simultáneas. */
  protected readonly ready = computed(
    () => !this.loading() && (!this.routeId() || this.version() !== undefined),
  );

  /** Spec 028: documentos caducados de los autocares; con alguno, el autocar no se puede asignar. */
  protected readonly expiredDocuments = signal<ExpiredVehicleDocument[]>([]);
  /** Spec 028: 409 de la API al asignar (sin plaza adaptada o documentación caducada), junto al botón. */
  private readonly assignConflict = signal<{ vehicleId: string; detail: string } | null>(null);

  /** Pasajeros de la ruta que necesitan plaza de silla de ruedas (spec 026). */
  private readonly wheelchairNeeded = computed(
    () => this.passengers().filter((p) => p.needsWheelchairSpace).length,
  );

  protected readonly vehicleOptions = computed(() =>
    withCurrent(this.vehicles(), this.assignedVehicleId(), (id) => ({
      id,
      plate: 'Vehículo asignado',
    })).map((v) => {
      const block = this.blockOf(v);
      return { ...v, label: block ? `${v.plate} · ${block.short}` : v.plate };
    }),
  );

  /**
   * Specs 026 y 028: por qué no se puede asignar el autocar elegido, o null. Como en la API, solo cuenta al cambiar
   * de autocar: el que ya tiene la ruta se puede volver a guardar (p. ej. para cambiar solo el conductor).
   */
  protected readonly assignBlock = computed(() => {
    const id = this.vehicleId();
    const vehicle = this.vehicles().find((v) => v.id === id);
    const conflict = this.assignConflict();
    if (conflict && conflict.vehicleId === id) {
      // El detalle de "Documentación caducada" ya nombra el autocar; el de plaza adaptada no.
      return conflict.detail.startsWith('El autocar ')
        ? conflict.detail
        : `No se puede asignar ${vehicle?.plate ?? 'este autocar'}: ${lowerFirst(conflict.detail)}`;
    }
    const block = vehicle ? this.blockOf(vehicle) : null;
    return block ? `No se puede asignar ${vehicle!.plate}: ${block.reason}` : null;
  });
  protected readonly driverOptions = computed(() =>
    withCurrent(this.drivers(), this.assignedDriverId(), (id) => ({
      id,
      email: '',
      fullName: 'Conductor asignado',
      role: 'Driver',
    })),
  );

  protected readonly canSave = computed(() => {
    const name = this.name().trim();
    const stops = this.stops();
    return (
      !this.busy() &&
      this.ready() &&
      name.length > 0 &&
      name.length <= MAX_NAME &&
      stops.length >= MIN_STOPS &&
      stops.length <= MAX_STOPS &&
      stops.every((s) => s.name.trim().length > 0 && s.name.trim().length <= MAX_NAME)
    );
  });

  protected readonly hint = computed(() => {
    const count = this.stops().length;
    if (count < MIN_STOPS) {
      return `Pincha en el mapa para añadir paradas: faltan ${MIN_STOPS - count}.`;
    }
    if (count > MAX_STOPS) {
      return `Una ruta admite como mucho ${MAX_STOPS} paradas.`;
    }
    return null;
  });

  /** Pasajeros en el orden de las paradas guardadas y, dentro de cada una, por nombre. */
  protected readonly sortedPassengers = computed(() => {
    const order = new Map(this.savedStops().map((s) => [s.id, s.order]));
    return [...this.passengers()].sort(
      (a, b) =>
        (order.get(a.stopId) ?? a.stopOrder) - (order.get(b.stopId) ?? b.stopOrder) ||
        a.fullName.localeCompare(b.fullName),
    );
  });

  protected readonly canAddPassenger = computed(
    () => !this.busy() && this.passengerName().trim().length > 0 && this.passengerStop() !== '',
  );

  constructor() {
    effect(() => {
      const element = this.mapElement();
      untracked(() => {
        if (element && !this.mapReady) {
          this.map.init(element.nativeElement, (latitude, longitude) =>
            this.addStop(latitude, longitude),
          );
          this.mapReady = true;
        } else if (!element && this.mapReady) {
          this.map.destroy();
          this.mapReady = false;
        }
      });
    });
    effect(() =>
      this.map.setStops(
        this.stops().map(({ name, latitude, longitude }) => ({ name, latitude, longitude })),
      ),
    );
    this.destroyRef.onDestroy(() => this.map.destroy());
  }

  ngOnInit(): void {
    const id = this.routeId();
    if (!id) {
      return;
    }

    this.loadRoute(id);
    this.loadLookups();
    this.loadPassengers(id);
  }

  /** Motivo por el que un autocar no se puede asignar a esta ruta (spec 028 y 026), o null. */
  private blockOf(vehicle: VehicleOption): { short: string; reason: string } | null {
    if (vehicle.id === this.assignedVehicleId()) {
      return null;
    }
    const expired = this.expiredDocuments().filter((d) => d.vehicleId === vehicle.id);
    if (expired.length > 0) {
      const list = expired
        .map((d) => `${documentLabel(d.type)} del ${spanishDate(d.expiresOn)}`)
        .join(', ');
      return {
        short: 'documentación caducada',
        reason: `tiene la documentación caducada (${list}). Renuévala en Flota.`,
      };
    }
    const needed = this.wheelchairNeeded();
    const spaces = vehicle.wheelchairSpaces ?? 0;
    if (needed > 0 && vehicle.wheelchairSpaces !== undefined && spaces < needed) {
      return {
        short: 'sin plaza adaptada',
        reason: `tiene ${spaces} ${spaces === 1 ? 'plaza adaptada' : 'plazas adaptadas'} y la ruta necesita ${needed}.`,
      };
    }
    return null;
  }

  protected chooseVehicle(id: string): void {
    this.vehicleId.set(id);
    this.assignConflict.set(null);
  }

  /** Vehículos y conductores para los selectores; si fallan, se vuelven a pedir al recargar. */
  private loadLookups(): void {
    this.api
      .expiredVehicleDocuments()
      .pipe(
        catchError(() => of([])),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((d) => this.expiredDocuments.set(d));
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

  protected reload(): void {
    const id = this.routeId();
    if (id) {
      this.error.set(null);
      this.canReload.set(false);
      this.loadRoute(id);
      this.loadPassengers(id);
      if (this.vehicles().length === 0 || this.drivers().length === 0) {
        this.loadLookups();
      }
    }
  }

  protected setName(value: string): void {
    this.name.set(value);
  }

  protected rename(key: number, value: string): void {
    this.patchStop(key, { name: value });
  }

  /** Siguiente "Parada N" libre: por encima de los ya dados y de los nombres actuales con ese patrón. */
  private takeStopNumber(stops: EditableStop[]): number {
    stops.forEach((s) => this.reserveStopNumber(s.name));
    return this.nextStopNumber++;
  }

  /** Si un nombre sigue el patrón "Parada N", el siguiente provisional empieza después de N. */
  private reserveStopNumber(name: string): void {
    const n = Number(/^Parada (\d+)$/.exec(name.trim())?.[1] ?? 0);
    this.nextStopNumber = Math.max(this.nextStopNumber, n + 1);
  }

  protected setTime(key: number, value: string): void {
    this.patchStop(key, { scheduledTime: value === '' ? null : value });
  }

  protected move(index: number, delta: -1 | 1): void {
    this.stops.update((stops) => {
      const target = index + delta;
      if (target < 0 || target >= stops.length) {
        return stops;
      }
      const next = [...stops];
      [next[index], next[target]] = [next[target], next[index]];
      return next;
    });
  }

  protected removeStop(key: number): void {
    this.stops.update((stops) => stops.filter((s) => s.key !== key));
  }

  protected save(): void {
    if (!this.canSave()) {
      return;
    }

    const id = this.routeId();
    const body: SaveRoute = {
      name: this.name().trim(),
      stops: this.stops().map((s) => ({
        ...(s.id ? { id: s.id } : {}),
        name: s.name.trim(),
        latitude: s.latitude,
        longitude: s.longitude,
        scheduledTime: sameMinute(s.originalTime, s.scheduledTime)
          ? s.originalTime!
          : s.scheduledTime,
      })),
    };
    if (id) {
      body.version = this.version();
    }

    this.saving.set(true);
    this.run(
      id ? this.api.update(id, body) : this.api.create(body),
      (route) => {
        if (!id) {
          void this.router.navigate(['/rutas', route.id]);
          return;
        }
        // Guardar las paradas no toca el vehículo o conductor elegidos y aún sin asignar.
        this.apply(route, { keepSelection: true });
        // Los nombres y el orden de las paradas han podido cambiar: se recargan los pasajeros.
        this.loadPassengers(id);
      },
      { offerReload: !!id, onDone: () => this.saving.set(false) },
    );
  }

  protected assign(): void {
    const id = this.routeId();
    if (!id || !this.ready() || this.assignBlock()) {
      return;
    }

    const body = {
      vehicleId: this.vehicleId() || null,
      driverId: this.driverId() || null,
      version: this.version(),
    };
    this.run(
      this.api.assign(id, body),
      (route) => {
        this.version.set(route.version);
        this.accessibilityRequest?.unsubscribe();
        this.accessibilityWarning.set(!!route.accessibilityWarning);
        this.assignedVehicleId.set(route.vehicleId ?? '');
        this.assignedDriverId.set(route.driverId ?? '');
      },
      { offerReload: true, inlineConflictFor: body.vehicleId ?? '' },
    );
  }

  protected addPassenger(): void {
    const id = this.routeId();
    if (!id || !this.canAddPassenger()) {
      return;
    }

    this.run(
      this.api.addPassenger(id, {
        fullName: this.passengerName().trim(),
        stopId: this.passengerStop(),
        // La API asume false: solo se envía cuando hace falta plaza.
        ...(this.passengerWheelchair() ? { needsWheelchairSpace: true } : {}),
      }),
      (p) => {
        // Si hay una recarga en marcha, su lista aún no lo trae: se añade al llegar.
        this.addedDuringLoad.set(p.id, p);
        this.passengers.update((list) => [...list, p]);
        this.passengerName.set('');
        this.passengerWheelchair.set(false);
        // Apuntar a alguien en silla puede dejar la ruta sin plaza adaptada (spec 026, CA-5).
        if (p.needsWheelchairSpace) {
          this.refreshAccessibility(id);
        }
      },
    );
  }

  protected removePassenger(passenger: Passenger): void {
    const id = this.routeId();
    if (id) {
      this.run(this.api.removePassenger(id, passenger.id), () => {
        this.removedDuringLoad.add(passenger.id);
        this.addedDuringLoad.delete(passenger.id);
        this.passengers.update((list) => list.filter((p) => p.id !== passenger.id));
        if (passenger.needsWheelchairSpace) {
          this.refreshAccessibility(id);
        }
      });
    }
  }

  /** Spec 021: genera el enlace de la familia y copia la URL completa para compartirla. */
  protected copyTrackingLink(passenger: Passenger): void {
    const id = this.routeId();
    if (id) {
      this.run(this.api.trackingLink(id, passenger.id), ({ url, expiresOn }) => {
        const full = `${location.origin}${url}`;
        this.passengers.update((list) =>
          list.map((p) => (p.id === passenger.id ? { ...p, hasTrackingLink: true } : p)),
        );
        if (!navigator.clipboard) {
          // Sin HTTPS el navegador no deja copiar: se enseña el enlace para copiarlo a mano.
          this.toast.error(`Copia este enlace para la familia: ${full}`);
          return;
        }
        // Spec 028: el enlace vale hasta el final del curso.
        const validity = expiresOn
          ? ` (válido hasta el ${spanishDate(expiresOn)}, fin de curso)`
          : '';
        navigator.clipboard
          .writeText(full)
          .then(() => this.toast.success(`Enlace de ${passenger.fullName} copiado${validity}`))
          .catch(() => this.toast.error(`No se pudo copiar. Enlace: ${full}`));
      });
    }
  }

  protected askDelete(): void {
    this.confirmingDelete.set(true);
  }

  protected cancelDelete(): void {
    this.confirmingDelete.set(false);
  }

  protected remove(): void {
    const id = this.routeId();
    if (id) {
      this.confirmingDelete.set(false);
      this.run(this.api.remove(id), () => void this.router.navigate(['/rutas']));
    }
  }

  /** Devuelve si la parada se añadió. Mientras carga o se guarda la ruta, la respuesta la sustituiría: se ignora. */
  private addStop(latitude: number, longitude: number): boolean {
    if (this.loading() || this.saving()) {
      return false;
    }
    this.stops.update((stops) => [
      ...stops,
      {
        key: this.nextKey++,
        name: `Parada ${this.takeStopNumber(stops)}`,
        latitude,
        longitude,
        scheduledTime: null,
      },
    ]);
    return true;
  }

  private patchStop(key: number, patch: Partial<EditableStop>): void {
    this.stops.update((stops) => stops.map((s) => (s.key === key ? { ...s, ...patch } : s)));
  }

  private loadRoute(id: string): void {
    this.loading.set(true);
    this.loadFailed.set(false);
    this.routeRequest?.unsubscribe();
    this.routeRequest = this.api
      .get(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (route) => {
          this.apply(route);
          this.loading.set(false);
        },
        error: (err: unknown) => {
          this.loading.set(false);
          this.loadFailed.set(true);
          this.error.set(describe(err));
        },
      });
  }

  private loadPassengers(id: string): void {
    this.passengersRequest?.unsubscribe();
    this.passengersFailed.set(false);
    this.addedDuringLoad.clear();
    this.removedDuringLoad.clear();
    this.passengersRequest = this.api
      .passengers(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (list) => {
          // La lista del servidor manda (nombres de parada al día), más lo apuntado o quitado mientras llegaba.
          const fresh = list.filter((p) => !this.removedDuringLoad.has(p.id));
          const missing = [...this.addedDuringLoad.values()].filter(
            (p) => !fresh.some((f) => f.id === p.id),
          );
          this.passengers.set([...fresh, ...missing]);
          this.addedDuringLoad.clear();
          this.removedDuringLoad.clear();
        },
        // No se muestra "no hay pasajeros" (sería falso): el panel dice que falló y ofrece reintentar.
        error: () => {
          this.passengers.set([]);
          this.passengersFailed.set(true);
        },
      });
  }

  protected retryPassengers(): void {
    const id = this.routeId();
    if (id) {
      this.loadPassengers(id);
    }
  }

  /** Vuelve a pedir solo el aviso de plaza adaptada (spec 026), sin tocar lo que se está editando. */
  private refreshAccessibility(id: string): void {
    this.accessibilityRequest?.unsubscribe();
    this.accessibilityRequest = this.api
      .get(id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (route) => this.accessibilityWarning.set(!!route.accessibilityWarning),
        error: () => undefined,
      });
  }

  private apply(route: RouteDetail, options: { keepSelection?: boolean } = {}): void {
    this.name.set(route.name);
    this.accessibilityRequest?.unsubscribe();
    this.accessibilityWarning.set(!!route.accessibilityWarning);
    this.version.set(route.version);
    this.assignedVehicleId.set(route.vehicleId ?? '');
    this.assignedDriverId.set(route.driverId ?? '');
    if (!options.keepSelection) {
      this.vehicleId.set(route.vehicleId ?? '');
      this.driverId.set(route.driverId ?? '');
    }
    const ordered = [...route.stops].sort((a, b) => a.order - b.order);
    this.stops.set(
      ordered.map((s) => ({
        key: this.nextKey++,
        id: s.id,
        name: s.name,
        latitude: s.latitude,
        longitude: s.longitude,
        scheduledTime: s.scheduledTime ? s.scheduledTime.slice(0, 5) : null,
        originalTime: s.scheduledTime,
      })),
    );
    // El siguiente "Parada N" no repite ninguno de los que ya tiene la ruta.
    this.nextStopNumber = Math.max(this.nextStopNumber, ordered.length + 1);
    ordered.forEach((s) => this.reserveStopNumber(s.name));
    this.savedStops.set(ordered.map((s) => ({ id: s.id, order: s.order, name: s.name })));
    if (!ordered.some((s) => s.id === this.passengerStop())) {
      this.passengerStop.set('');
    }
  }

  private run<T>(
    call: Observable<T>,
    onSuccess: (result: T) => void,
    options: { offerReload?: boolean; onDone?: () => void; inlineConflictFor?: string } = {},
  ): void {
    this.busy.set(true);
    this.error.set(null);
    this.canReload.set(false);
    call.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: (result) => {
        this.busy.set(false);
        options.onDone?.();
        onSuccess(result);
      },
      error: (err: unknown) => {
        this.busy.set(false);
        options.onDone?.();
        // Specs 026 y 028: el autocar no se puede asignar. El motivo va junto al botón "Asignar", no arriba.
        const title = (
          err instanceof HttpErrorResponse ? (err.error as { title?: string } | null) : null
        )?.title;
        if (
          options.inlineConflictFor !== undefined &&
          err instanceof HttpErrorResponse &&
          err.status === 409 &&
          (title === NO_WHEELCHAIR_SPACE || title === EXPIRED_DOCUMENTS)
        ) {
          this.assignConflict.set({ vehicleId: options.inlineConflictFor, detail: describe(err) });
          return;
        }
        this.error.set(describe(err));
        this.canReload.set(
          !!options.offerReload &&
            err instanceof HttpErrorResponse &&
            err.status === 409 &&
            // Spec 026: faltar plazas de silla no se arregla recargando.
            title !== NO_WHEELCHAIR_SPACE,
        );
      },
    });
  }
}

const NO_WHEELCHAIR_SPACE = 'Sin plaza adaptada';
const EXPIRED_DOCUMENTS = 'Documentación caducada';

function lowerFirst(text: string): string {
  return text.charAt(0).toLowerCase() + text.slice(1);
}

/** "2026-12-03" → "03/12/2026". */
function spanishDate(iso: string): string {
  const [year, month, day] = iso.slice(0, 10).split('-');
  return `${day}/${month}/${year}`;
}

/** "ITV", "seguro", "tacógrafo": en minúscula salvo la sigla. */
function documentLabel(type: string): string {
  const label = DOCUMENT_TYPES[type as ComplianceDocumentType] ?? type;
  return label === label.toUpperCase() ? label : label.toLowerCase();
}

/** La hora no se ha tocado y la original lleva segundos que el campo "HH:mm" perdería. */
function sameMinute(original: string | null | undefined, edited: string | null): boolean {
  return (
    !!original &&
    !!edited &&
    original.slice(0, 5) === edited &&
    original.length > 5 &&
    !original.endsWith(':00')
  );
}

/** Añade la opción ya asignada si no está en la lista (no se cargó o ya no existe), para no enviar otra sin querer. */
function withCurrent<T extends { id: string }>(
  options: T[],
  current: string,
  placeholder: (id: string) => T,
): T[] {
  return current && !options.some((o) => o.id === current)
    ? [placeholder(current), ...options]
    : options;
}

/** Mensaje para la oficina: el `detail` del ProblemDetails, los errores de validación o uno genérico. */
function describe(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    const problem = err.error as { detail?: string; errors?: Record<string, string[]> } | null;
    if (err.status === 400 && problem?.errors) {
      return Object.values(problem.errors).flat().join(' ');
    }
    if (problem?.detail) {
      return problem.detail;
    }
    if (err.status === 401 || err.status === 403) {
      return 'No tienes permiso para gestionar rutas. Inicia sesión como admin u oficina.';
    }
    if (err.status === 404) {
      return 'La ruta o el pasajero ya no existe.';
    }
    if (err.status !== 0) {
      return `La API ha respondido con un error (${err.status}). Inténtalo de nuevo.`;
    }
  }
  return 'No se ha podido contactar con la API. Inténtalo de nuevo.';
}
