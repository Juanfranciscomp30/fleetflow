import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import {
  AbstractControl,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Icon } from '../../design/icon';
import { ToastService } from '../../design/toast.service';
import { VehicleDocuments } from '../documents/vehicle-documents';
import { SaveVehicle, Vehicle } from './vehicle';
import { VehiclesService } from './vehicles.service';

/** Pantalla de Flota: listado de vehículos de la empresa con alta, edición y baja (spec 002, CA-12). */
@Component({
  selector: 'app-vehicles-page',
  imports: [ReactiveFormsModule, Icon, VehicleDocuments],
  templateUrl: './vehicles-page.html',
  styleUrl: './vehicles-page.scss',
})
export class VehiclesPage implements OnInit {
  private readonly service = inject(VehiclesService);
  private readonly toasts = inject(ToastService);

  protected readonly vehicles = signal<Vehicle[]>([]);
  protected readonly totalSeats = computed(() =>
    this.vehicles().reduce((sum, v) => sum + v.seats, 0),
  );
  protected readonly loading = signal(true);
  /** La última carga del listado falló: no se muestran resumen ni estado vacío (serían falsos). */
  protected readonly failed = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Vehículo en edición; null = el formulario da de alta. */
  protected readonly editing = signal<Vehicle | null>(null);
  /** Id del vehículo cuya ficha de documentos está abierta (spec 022, CA-8). */
  private readonly documentsOfId = signal<string | null>(null);
  /** Se toma de la lista cargada: si se edita la matrícula, la ficha muestra la nueva. */
  protected readonly documentsOf = computed(
    () => this.vehicles().find((v) => v.id === this.documentsOfId()) ?? null,
  );

  protected readonly form = inject(NonNullableFormBuilder).group({
    plate: ['', [Validators.required, plateValidator]],
    brand: ['', [Validators.required, Validators.maxLength(50)]],
    model: ['', [Validators.required, Validators.maxLength(50)]],
    // Vacío al empezar (no "0"): Validators.required obliga a escribirlo antes de guardar.
    seats: [
      null as unknown as number,
      [Validators.required, Validators.min(1), Validators.max(90)],
    ],
    /** Plazas para silla de ruedas (spec 026): 0 = no adaptado. */
    wheelchairSpaces: [0, [Validators.required, Validators.min(0), Validators.max(10)]],
  });

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.error.set(null);
    this.service.list().subscribe({
      next: (vehicles) => {
        this.vehicles.set(vehicles);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(describe(err));
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected edit(vehicle: Vehicle): void {
    this.editing.set(vehicle);
    this.error.set(null);
    this.form.setValue({
      plate: vehicle.plate,
      brand: vehicle.brand,
      model: vehicle.model,
      seats: vehicle.seats,
      wheelchairSpaces: vehicle.wheelchairSpaces ?? 0,
    });
  }

  protected cancel(): void {
    this.editing.set(null);
    this.error.set(null);
    this.form.reset();
  }

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const current = this.editing();
    const { wheelchairSpaces, ...data } = this.form.getRawValue();
    // 0 es el valor por defecto de la API: solo se envía si el vehículo está adaptado.
    const request: SaveVehicle = wheelchairSpaces > 0 ? { ...data, wheelchairSpaces } : data;
    const call = current ? this.service.update(current.id, request) : this.service.create(request);

    const plate = request.plate.trim().toUpperCase();
    call.subscribe({
      next: () => {
        this.toasts.success(
          current ? `Cambios de ${plate} guardados.` : `Vehículo ${plate} dado de alta.`,
        );
        this.cancel();
        this.load();
      },
      error: (err: unknown) => this.fail(err),
    });
  }

  protected showDocuments(vehicle: Vehicle): void {
    this.documentsOfId.set(vehicle.id);
  }

  protected closeDocuments(): void {
    this.documentsOfId.set(null);
  }

  protected remove(vehicle: Vehicle): void {
    if (!confirm(`¿Dar de baja el vehículo ${vehicle.plate}?`)) {
      return;
    }

    this.service.delete(vehicle.id).subscribe({
      next: () => {
        this.toasts.success(`Vehículo ${vehicle.plate} dado de baja.`);
        if (this.editing()?.id === vehicle.id) {
          this.cancel();
        }
        if (this.documentsOfId() === vehicle.id) {
          this.closeDocuments();
        }
        this.load();
      },
      error: (err: unknown) => this.fail(err),
    });
  }

  protected wheelchairTitle(spaces: number): string {
    return `${spaces} ${spaces === 1 ? 'plaza' : 'plazas'} para silla de ruedas`;
  }

  /** Muestra el error; si el vehículo ya no existe (404), recarga para quitarlo de la tabla. */
  private fail(err: unknown): void {
    if (err instanceof HttpErrorResponse && err.status === 404) {
      this.cancel();
      this.load();
    }
    this.error.set(describe(err));
  }
}

/** Misma regla que el backend: tras quitar espacios y guiones, entre 4 y 15 letras o dígitos. */
function plateValidator(control: AbstractControl<string>): ValidationErrors | null {
  const value = control.value ?? '';
  if (value === '') {
    return null; // De eso se encarga Validators.required.
  }

  return /^[A-Za-z0-9]{4,15}$/.test(value.replace(/[\s-]/g, '')) ? null : { plate: true };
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
    case 401:
      return 'Inicia sesión para ver la flota.';
    case 403:
      return 'Tu usuario no tiene permiso para gestionar la flota.';
    case 404:
      return 'El vehículo ya no existe.';
    case 409:
      return 'Ya existe un vehículo con esa matrícula.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
