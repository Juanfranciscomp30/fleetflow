import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, OnDestroy, OnInit, signal } from '@angular/core';
import {
  AbstractControl,
  FormControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Subscription } from 'rxjs';
import { Icon, IconName } from '../design/icon';
import { ToastService } from '../design/toast.service';
import { Vehicle } from '../fleet/vehicles/vehicle';
import {
  Incident,
  INCIDENT_STATUSES,
  INCIDENT_TYPES,
  IncidentStatus,
  IncidentSummary,
  IncidentType,
} from './incident';
import { IncidentsService } from './incidents.service';

/** Pantalla de Incidencias: listado filtrable, reporte y detalle con historial y cambios de estado (spec 005, CA-13). */
@Component({
  selector: 'app-incidents-page',
  imports: [ReactiveFormsModule, DatePipe, Icon],
  templateUrl: './incidents-page.html',
  styleUrl: './incidents-page.scss',
})
export class IncidentsPage implements OnInit, OnDestroy {
  private readonly service = inject(IncidentsService);
  private readonly toasts = inject(ToastService);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly types = Object.entries(INCIDENT_TYPES) as [IncidentType, string][];
  protected readonly statuses = Object.entries(INCIDENT_STATUSES) as [IncidentStatus, string][];
  protected readonly typeLabel = INCIDENT_TYPES;
  protected readonly statusLabel = INCIDENT_STATUSES;
  protected readonly typeIcon: Record<IncidentType, IconName> = {
    Breakdown: 'bus',
    Delay: 'clock',
    Accident: 'alert',
    Passenger: 'users',
  };

  protected readonly incidents = signal<IncidentSummary[]>([]);
  protected readonly vehicles = signal<Vehicle[]>([]);
  protected readonly selected = signal<Incident | null>(null);
  protected readonly loading = signal(true);
  /** La última carga del listado falló: no se muestran resumen ni estado vacío (serían falsos). */
  protected readonly failed = signal(false);
  /** Petición de listado en curso: se cancela si cambia el filtro antes de que responda. */
  private listing?: Subscription;
  /** Filtro con el que se pidió el listado que se ve. */
  protected readonly listedStatus = signal<IncidentStatus | ''>('');
  /** Última incidencia pedida con "Ver": descarta respuestas de clics anteriores que lleguen tarde. */
  private opening: string | null = null;
  protected readonly error = signal<string | null>(null);

  protected readonly statusFilter = new FormControl<IncidentStatus | ''>('', { nonNullable: true });
  protected readonly comment = new FormControl('', { nonNullable: true });

  /** Aviso a las familias de la ruta (spec 025). */
  protected readonly notice = this.fb.group({
    message: ['', [Validators.required, Validators.minLength(10), Validators.maxLength(500)]],
    delayMinutes: this.fb.control<number | null>(null, [Validators.min(5), Validators.max(180)]),
  });
  /** Texto tras enviar el aviso: "Avisadas N familias". */
  protected readonly noticeSent = signal<string | null>(null);
  protected readonly noticeError = signal<string | null>(null);

  protected readonly form = this.fb.group(
    {
      type: this.fb.control<IncidentType | ''>('', Validators.required),
      title: ['', [Validators.required, Validators.maxLength(120)]],
      description: ['', Validators.maxLength(2000)],
      vehicleId: [''],
      routeId: ['', Validators.pattern(GUID)],
    },
    { validators: vehicleOrRoute },
  );

  ngOnInit(): void {
    this.load();
    // Si no se pueden cargar los vehículos, el desplegable queda vacío y aún se puede indicar la ruta.
    this.service.vehicles().subscribe({
      next: (vehicles) => this.vehicles.set(vehicles),
      error: () => this.vehicles.set([]),
    });
    this.statusFilter.valueChanges.subscribe(() => this.load());
  }

  ngOnDestroy(): void {
    this.listing?.unsubscribe();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.error.set(null);
    const status = this.statusFilter.value;
    this.listing?.unsubscribe();
    this.listing = this.service.list(status || null).subscribe({
      next: (incidents) => {
        this.listedStatus.set(status);
        this.incidents.set(incidents);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(describe(err));
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected report(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    this.service
      .report({
        type: value.type as IncidentType,
        title: value.title.trim(),
        description: value.description.trim() || null,
        vehicleId: value.vehicleId || null,
        routeId: value.routeId.trim() || null,
      })
      .subscribe({
        next: () => {
          this.toasts.success('Incidencia reportada.');
          this.error.set(null);
          this.form.reset();
          this.load();
        },
        error: (err: unknown) => this.error.set(describe(err)),
      });
  }

  protected open(incident: IncidentSummary): void {
    this.comment.reset();
    this.resetNotice();
    this.opening = incident.id;
    this.service.get(incident.id).subscribe({
      next: (detail) => {
        if (detail.id !== this.opening) {
          return; // Llegó tarde la respuesta de un clic anterior.
        }
        this.error.set(null);
        this.selected.set(detail);
      },
      error: (err: unknown) => this.error.set(describe(err)),
    });
  }

  protected close(): void {
    this.selected.set(null);
  }

  protected changeStatus(to: IncidentStatus): void {
    const current = this.selected();
    if (!current) {
      return;
    }

    this.service.changeStatus(current.id, to, this.comment.value.trim() || null).subscribe({
      next: (updated) => {
        this.toasts.success(`Incidencia pasada a ${this.statusLabel[to]}.`);
        this.error.set(null);
        this.comment.reset();
        this.selected.set(updated);
        this.load();
      },
      error: (err: unknown) => this.error.set(describe(err)),
    });
  }

  /**
   * Solo retrasos o averías con ruta, aún abiertos o en curso, y para quien gestiona incidencias
   * (al conductor no se le ofrecen transiciones). Las mismas reglas que el backend (spec 025).
   */
  protected canNotify(incident: Incident): boolean {
    return (
      (incident.type === 'Delay' || incident.type === 'Breakdown') &&
      !!incident.routeId &&
      (incident.status === 'Open' || incident.status === 'InProgress') &&
      incident.allowedTransitions.length > 0
    );
  }

  protected sendNotice(): void {
    const current = this.selected();
    if (!current) {
      return;
    }
    if (this.notice.invalid) {
      this.notice.markAllAsTouched();
      return;
    }

    const { message, delayMinutes } = this.notice.getRawValue();
    this.noticeSent.set(null);
    this.noticeError.set(null);
    this.service
      .sendFamilyNotice(current.id, { message: message.trim(), delayMinutes: delayMinutes ?? null })
      .subscribe({
        next: ({ recipients }) => {
          this.noticeSent.set(
            recipients === 1 ? 'Avisada 1 familia' : `Avisadas ${recipients} familias`,
          );
          this.notice.reset();
        },
        error: (err: unknown) => this.noticeError.set(describeNotice(err)),
      });
  }

  private resetNotice(): void {
    this.notice.reset();
    this.noticeSent.set(null);
    this.noticeError.set(null);
  }

  /** Incidencias del listado en ese estado (resumen, spec 014 CA-8). */
  protected count(status: IncidentStatus): number {
    return this.incidents().filter((incident) => incident.status === status).length;
  }

  protected plateOf(vehicleId: string | null): string {
    return this.vehicles().find((v) => v.id === vehicleId)?.plate ?? '';
  }
}

const GUID = /^\s*[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\s*$/;

/** Misma regla que el backend: hace falta el vehículo, la ruta o ambos. */
function vehicleOrRoute(group: AbstractControl): ValidationErrors | null {
  const { vehicleId, routeId } = group.value as { vehicleId: string; routeId: string };
  return vehicleId || routeId?.trim() ? null : { vehicleOrRoute: true };
}

/** Errores propios del aviso a las familias (spec 025); el resto, como siempre. */
function describeNotice(err: unknown): string {
  if (err instanceof HttpErrorResponse) {
    if (err.status === 429) {
      return 'Ya se avisó a las familias hace menos de 15 minutos. Espera un poco antes de repetir el aviso.';
    }
    if (err.status === 409) {
      return 'Esta incidencia ya no admite avisos: debe ser un retraso o una avería con ruta, abierta o en curso.';
    }
  }
  return describe(err);
}

/** Traduce los errores de la API (ProblemDetails) a un mensaje para la oficina o el conductor. */
function describe(err: unknown): string {
  if (!(err instanceof HttpErrorResponse)) {
    return 'Error inesperado.';
  }

  switch (err.status) {
    case 400: {
      const errors = (err.error?.errors ?? {}) as Record<string, string[]>;
      return Object.values(errors).flat().join(' ') || 'Datos no válidos.';
    }
    case 401:
      return 'Inicia sesión para ver las incidencias.';
    case 403:
      return 'Tu usuario no tiene permiso para esta acción.';
    case 404:
      return 'La incidencia ya no existe.';
    case 409:
      return 'El estado de la incidencia ha cambiado y ya no permite ese cambio. Recarga el detalle.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
