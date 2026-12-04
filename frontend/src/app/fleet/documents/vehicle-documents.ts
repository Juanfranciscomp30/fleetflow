import { HttpErrorResponse } from '@angular/common/http';
import { Component, effect, inject, input, output, signal, untracked } from '@angular/core';
import { Subscription } from 'rxjs';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Icon } from '../../design/icon';
import { ToastService } from '../../design/toast.service';
import { Vehicle } from '../vehicles/vehicle';
import {
  ComplianceDocument,
  DOCUMENT_TYPES,
  formatDay,
  STATUS_TONES,
  statusText,
  VEHICLE_DOCUMENT_TYPES,
  VehicleDocumentType,
} from './compliance-document';
import { ComplianceDocumentsService } from './compliance-documents.service';

/** Ficha de documentos de un vehículo con su semáforo de caducidad (spec 022, CA-8). */
@Component({
  selector: 'app-vehicle-documents',
  imports: [ReactiveFormsModule, Icon],
  templateUrl: './vehicle-documents.html',
  styleUrl: './vehicle-documents.scss',
})
export class VehicleDocuments {
  private readonly service = inject(ComplianceDocumentsService);
  private readonly toasts = inject(ToastService);

  readonly vehicle = input.required<Vehicle>();
  readonly closed = output<void>();

  protected readonly typeLabel = DOCUMENT_TYPES;
  protected readonly types = VEHICLE_DOCUMENT_TYPES;
  protected readonly tone = STATUS_TONES;
  protected readonly statusText = statusText;
  protected readonly formatDay = formatDay;

  protected readonly documents = signal<ComplianceDocument[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Documento que se está renovando; null = el formulario da de alta. */
  protected readonly editing = signal<ComplianceDocument | null>(null);
  /** Guardado en curso: evita enviar dos veces el mismo alta. */
  protected readonly saving = signal(false);
  /** Carga en curso: se cancela si cambia el vehículo, para no mostrar los documentos de otro. */
  private loadSubscription?: Subscription;

  protected readonly form = inject(NonNullableFormBuilder).group({
    type: ['Itv' as VehicleDocumentType, Validators.required],
    expiresOn: ['', Validators.required],
    reference: ['', Validators.maxLength(50)],
  });

  constructor() {
    // Al cambiar de vehículo, se cargan sus documentos y se limpia el formulario.
    effect(() => {
      const id = this.vehicle().id;
      untracked(() => {
        this.cancel();
        this.load(id);
      });
    });
  }

  protected load(vehicleId = this.vehicle().id): void {
    this.loadSubscription?.unsubscribe();
    this.loading.set(true);
    this.failed.set(false);
    this.error.set(null);
    this.loadSubscription = this.service.list({ vehicleId }).subscribe({
      next: (documents) => {
        this.documents.set(documents);
        this.loading.set(false);
      },
      error: () => {
        // El estado "No se han podido cargar" ya lo explica y ofrece Reintentar.
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected renew(document: ComplianceDocument): void {
    this.editing.set(document);
    this.error.set(null);
    this.form.setValue({
      type: document.type as VehicleDocumentType,
      expiresOn: document.expiresOn,
      reference: document.reference ?? '',
    });
    // Renovar es cambiar la fecha (o la referencia): el tipo no se toca.
    this.form.controls.type.disable();
  }

  protected cancel(): void {
    this.editing.set(null);
    this.error.set(null);
    this.form.reset();
    this.form.controls.type.enable();
  }

  protected save(): void {
    if (this.form.invalid || this.saving()) {
      this.form.markAllAsTouched();
      return;
    }

    const current = this.editing();
    const value = this.form.getRawValue();
    const type = current ? (current.type as VehicleDocumentType) : value.type;
    const request = {
      type,
      vehicleId: this.vehicle().id,
      driverUserId: null,
      reference: value.reference.trim() || null,
      expiresOn: value.expiresOn,
    };
    const call = current ? this.service.update(current.id, request) : this.service.create(request);

    this.saving.set(true);
    call.subscribe({
      next: () => {
        this.saving.set(false);
        this.toasts.success(
          current
            ? `Documento ${DOCUMENT_TYPES[type]} renovado hasta el ${formatDay(value.expiresOn)}.`
            : `Documento ${DOCUMENT_TYPES[type]} añadido a ${this.vehicle().plate}.`,
        );
        this.cancel();
        this.load();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.error.set(describe(err));
      },
    });
  }

  protected remove(document: ComplianceDocument): void {
    if (
      !confirm(
        `¿Dar de baja el documento ${DOCUMENT_TYPES[document.type]} de ${this.vehicle().plate}?`,
      )
    ) {
      return;
    }

    this.service.delete(document.id).subscribe({
      next: () => {
        this.toasts.success(`Documento ${DOCUMENT_TYPES[document.type]} dado de baja.`);
        if (this.editing()?.id === document.id) {
          this.cancel();
        }
        this.load();
      },
      error: (err: unknown) => this.error.set(describe(err)),
    });
  }
}

/** Traduce los errores de la API (ProblemDetails) a un mensaje para la oficina. */
function describe(err: unknown): string {
  if (!(err instanceof HttpErrorResponse)) {
    return 'Error inesperado.';
  }

  switch (err.status) {
    case 400: {
      const errors = (err.error?.errors ?? {}) as Record<string, string[]>;
      return Object.values(errors).flat().join(' ') || 'Datos no válidos.';
    }
    case 403:
      return 'Tu usuario no tiene permiso para gestionar documentos.';
    case 404:
      return 'El documento ya no existe.';
    case 409:
      return 'Este vehículo ya tiene un documento de ese tipo: renuévalo cambiando su fecha.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
