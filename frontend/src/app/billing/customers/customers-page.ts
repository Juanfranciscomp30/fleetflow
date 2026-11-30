import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import {
  FormArray,
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Icon } from '../../design/icon';
import { ToastService } from '../../design/toast.service';
import { formatEuros } from '../invoices/invoice';
import { Customer, SaveCustomer, Tariff } from './customer';
import { CustomersService } from './customers.service';

type TariffForm = FormGroup<{
  description: FormControl<string>;
  monthlyFee: FormControl<number>;
  pricePerPassenger: FormControl<number>;
  passengers: FormControl<number>;
}>;

/** Importe mensual de una tarifa: cuota + precio por pasajero × pasajeros (spec 004). */
export function tariffMonthly(tariff: Tariff): number {
  return tariff.monthlyFee + tariff.pricePerPassenger * tariff.passengers;
}

/** Pantalla de clientes y tarifas (spec 018). */
@Component({
  selector: 'app-customers-page',
  imports: [ReactiveFormsModule, Icon],
  templateUrl: './customers-page.html',
  styleUrl: './customers-page.scss',
})
export class CustomersPage implements OnInit {
  private readonly service = inject(CustomersService);
  private readonly toasts = inject(ToastService);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly customers = signal<Customer[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  /** Cliente en edición; null = el formulario da de alta. */
  protected readonly editing = signal<Customer | null>(null);

  protected readonly totalMonthly = computed(() =>
    this.customers().reduce((sum, c) => sum + this.monthly(c), 0),
  );

  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(200)]],
    taxId: ['', Validators.maxLength(20)],
    email: ['', [Validators.required, Validators.email]],
    address: ['', Validators.maxLength(300)],
    tariffs: this.fb.array<TariffForm>([]),
  });

  protected get tariffs(): FormArray<TariffForm> {
    return this.form.controls.tariffs;
  }

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.error.set(null);
    this.service.list().subscribe({
      next: (customers) => {
        this.customers.set(customers);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(describe(err));
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected monthly(customer: Customer): number {
    return customer.tariffs.reduce((sum, t) => sum + tariffMonthly(t), 0);
  }

  protected money(amount: number): string {
    return `${formatEuros(amount)} €`;
  }

  protected addTariff(tariff?: Tariff): void {
    this.tariffs.push(
      this.fb.group({
        description: [tariff?.description ?? '', [Validators.required, Validators.maxLength(200)]],
        monthlyFee: [tariff?.monthlyFee ?? 0, [Validators.min(0)]],
        pricePerPassenger: [tariff?.pricePerPassenger ?? 0, [Validators.min(0)]],
        passengers: [
          tariff?.passengers ?? 0,
          [Validators.min(0), Validators.max(1000), Validators.pattern(/^\d+$/)],
        ],
      }),
    );
  }

  protected removeTariff(index: number): void {
    this.tariffs.removeAt(index);
  }

  protected edit(customer: Customer): void {
    this.editing.set(customer);
    this.error.set(null);
    this.tariffs.clear();
    customer.tariffs.forEach((t) => this.addTariff(t));
    this.form.patchValue({
      name: customer.name,
      taxId: customer.taxId ?? '',
      email: customer.email,
      address: customer.address ?? '',
    });
  }

  protected cancel(): void {
    this.editing.set(null);
    this.error.set(null);
    this.tariffs.clear();
    this.form.reset();
  }

  protected save(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const request: SaveCustomer = {
      name: value.name.trim(),
      taxId: value.taxId.trim() || null,
      email: value.email.trim(),
      address: value.address.trim() || null,
      tariffs: value.tariffs.map((t) => ({
        description: t.description.trim(),
        routeId: null,
        monthlyFee: Number(t.monthlyFee) || 0,
        pricePerPassenger: Number(t.pricePerPassenger) || 0,
        passengers: Number(t.passengers) || 0,
      })),
    };
    const current = this.editing();
    const call = current ? this.service.update(current.id, request) : this.service.create(request);

    this.saving.set(true);
    call.subscribe({
      next: () => {
        this.saving.set(false);
        this.toasts.success(`Cliente ${request.name} guardado.`);
        // Si mientras tanto se ha empezado a editar otro cliente, no se pisa ese formulario.
        if (this.editing() === current) {
          this.cancel();
        }
        this.load();
      },
      error: (err: unknown) => {
        this.saving.set(false);
        this.error.set(describe(err));
      },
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
      return 'Inicia sesión para ver los clientes.';
    case 403:
      return 'Tu usuario no tiene permiso para gestionar clientes.';
    case 404:
      return 'El cliente ya no existe.';
    case 409:
      return 'Ya existe un cliente con ese nombre.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
