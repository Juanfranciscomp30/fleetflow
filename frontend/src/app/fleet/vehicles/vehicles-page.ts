import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Vehicle } from './vehicle';
import { VehiclesService } from './vehicles.service';

/** Pantalla de Flota: listado de vehículos de la empresa con alta, edición y baja (spec 002, CA-12). */
@Component({
  selector: 'app-vehicles-page',
  imports: [ReactiveFormsModule],
  templateUrl: './vehicles-page.html',
  styleUrl: './vehicles-page.scss',
})
export class VehiclesPage implements OnInit {
  private readonly service = inject(VehiclesService);

  protected readonly vehicles = signal<Vehicle[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);
  /** Vehículo en edición; null = el formulario da de alta. */
  protected readonly editing = signal<Vehicle | null>(null);

  protected readonly form = inject(NonNullableFormBuilder).group({
    plate: ['', [Validators.required, Validators.pattern(/^[A-Za-z0-9 -]{4,20}$/)]],
    brand: ['', [Validators.required, Validators.maxLength(50)]],
    model: ['', [Validators.required, Validators.maxLength(50)]],
    seats: [0, [Validators.required, Validators.min(1), Validators.max(90)]],
  });

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.service.list().subscribe({
      next: (vehicles) => {
        this.vehicles.set(vehicles);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(describe(err));
        this.loading.set(false);
      },
    });
  }

  protected edit(vehicle: Vehicle): void {
    this.editing.set(vehicle);
    this.error.set(null);
    this.form.setValue({ plate: vehicle.plate, brand: vehicle.brand, model: vehicle.model, seats: vehicle.seats });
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
    const request = this.form.getRawValue();
    const call = current ? this.service.update(current.id, request) : this.service.create(request);

    call.subscribe({
      next: () => {
        this.cancel();
        this.load();
      },
      error: (err: unknown) => this.error.set(describe(err)),
    });
  }

  protected remove(vehicle: Vehicle): void {
    if (!confirm(`¿Dar de baja el vehículo ${vehicle.plate}?`)) {
      return;
    }

    this.service.delete(vehicle.id).subscribe({
      next: () => {
        if (this.editing()?.id === vehicle.id) {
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
    case 401:
      return 'Inicia sesión para ver la flota.';
    case 403:
      return 'Tu usuario no tiene permiso para gestionar la flota.';
    case 404:
      return 'El vehículo ya no existe.';
    case 409:
      return 'Ya existe un vehículo con esa matrícula.';
    default:
      return 'No se ha podido contactar con el servidor.';
  }
}
