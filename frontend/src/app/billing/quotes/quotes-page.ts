import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {
  FormArray,
  FormControl,
  FormGroup,
  NonNullableFormBuilder,
  ReactiveFormsModule,
  Validators,
} from '@angular/forms';
import { Observable } from 'rxjs';
import { Icon } from '../../design/icon';
import { ToastService } from '../../design/toast.service';
import { Customer } from '../customers/customer';
import { CustomersService } from '../customers/customers.service';
import { formatEuros } from '../invoices/invoice';
import {
  Quote,
  QuoteLine,
  quoteTotals,
  QuoteStatus,
  SaveQuote,
  STATUS_LABELS,
  STATUS_TONES,
} from './quote';
import { QuotesService } from './quotes.service';

type LineForm = FormGroup<{
  concept: FormControl<string>;
  quantity: FormControl<number>;
  unitPrice: FormControl<number>;
}>;

/** Pestaña Presupuestos de Facturas: listado con chips de estado, formulario con líneas y acciones (spec 024, CA-9). */
@Component({
  selector: 'app-quotes-page',
  imports: [ReactiveFormsModule, Icon],
  templateUrl: './quotes-page.html',
  styleUrl: './quotes-page.scss',
})
export class QuotesPage implements OnInit {
  private readonly service = inject(QuotesService);
  private readonly customersService = inject(CustomersService);
  private readonly toasts = inject(ToastService);
  private readonly fb = inject(NonNullableFormBuilder);

  protected readonly statuses = Object.keys(STATUS_LABELS) as QuoteStatus[];
  protected readonly quotes = signal<Quote[]>([]);
  protected readonly customers = signal<Customer[]>([]);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly saving = signal(false);
  protected readonly busy = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly statusFilter = signal<QuoteStatus | null>(null);
  /** Presupuesto en edición; null = el formulario da de alta. */
  protected readonly editing = signal<Quote | null>(null);

  protected readonly form = this.fb.group({
    customerId: ['', Validators.required],
    serviceDate: ['', Validators.required],
    origin: ['', [Validators.required, Validators.maxLength(200)]],
    destination: ['', [Validators.required, Validators.maxLength(200)]],
    passengers: [1, [Validators.required, Validators.min(1), Validators.max(90)]],
    vatRate: [10, [Validators.required, Validators.min(0), Validators.max(21)]],
    validUntil: [''],
    lines: this.fb.array<LineForm>([]),
  });

  /** Base, IVA y total del formulario, recalculados en cada cambio. */
  protected readonly totals = signal(quoteTotals([], 10));

  constructor() {
    this.addLine();
    this.form.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.recalculate());
  }

  protected get lines(): FormArray<LineForm> {
    return this.form.controls.lines;
  }

  ngOnInit(): void {
    this.load();
    this.customersService.list().subscribe({
      next: (customers) => this.customers.set(customers),
      error: (err: unknown) => this.error.set(describe(err)),
    });
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.service.list(this.statusFilter() ?? undefined).subscribe({
      next: (quotes) => {
        this.quotes.set(quotes);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(describe(err));
        this.failed.set(true);
        this.loading.set(false);
      },
    });
  }

  protected filter(value: string): void {
    this.statusFilter.set((value || null) as QuoteStatus | null);
    this.error.set(null);
    this.load();
  }

  protected label(status: QuoteStatus): string {
    return STATUS_LABELS[status];
  }

  protected tone(status: QuoteStatus): string | null {
    return STATUS_TONES[status];
  }

  protected money(amount: number): string {
    return `${formatEuros(amount)} €`;
  }

  /** "2027-01-20" → "20/01/2027". */
  protected date(value: string): string {
    const [year, month, day] = value.split('-');
    return `${day}/${month}/${year}`;
  }

  protected addLine(line?: QuoteLine): void {
    this.lines.push(
      this.fb.group({
        concept: [line?.concept ?? '', [Validators.required, Validators.maxLength(200)]],
        quantity: [line?.quantity ?? 1, [Validators.required, Validators.min(0.01)]],
        unitPrice: [line?.unitPrice ?? 0, [Validators.required, Validators.min(0)]],
      }),
    );
  }

  protected removeLine(index: number): void {
    this.lines.removeAt(index);
  }

  protected edit(quote: Quote): void {
    this.editing.set(quote);
    this.error.set(null);
    this.lines.clear({ emitEvent: false });
    quote.lines.forEach((l) => this.addLine(l));
    this.form.patchValue({
      customerId: quote.customerId,
      serviceDate: quote.serviceDate,
      origin: quote.origin,
      destination: quote.destination,
      passengers: quote.passengers,
      vatRate: quote.vatRate,
      validUntil: quote.validUntil,
    });
  }

  protected cancel(): void {
    this.editing.set(null);
    this.error.set(null);
    this.lines.clear({ emitEvent: false });
    this.form.reset();
    this.addLine();
  }

  protected save(): void {
    if (this.lines.length === 0) {
      this.error.set('Añade al menos una línea al presupuesto.');
      return;
    }

    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    const request: SaveQuote = {
      customerId: value.customerId,
      serviceDate: value.serviceDate,
      origin: value.origin.trim(),
      destination: value.destination.trim(),
      passengers: Number(value.passengers),
      lines: value.lines.map((l) => ({
        concept: l.concept.trim(),
        quantity: Number(l.quantity),
        unitPrice: Number(l.unitPrice),
      })),
      vatRate: Number(value.vatRate),
      validUntil: value.validUntil || null,
    };
    const current = this.editing();
    const call = current ? this.service.update(current.id, request) : this.service.create(request);

    this.saving.set(true);
    call.subscribe({
      next: () => {
        this.saving.set(false);
        this.toasts.success('Presupuesto guardado en borrador.');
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

  protected send(quote: Quote): void {
    if (
      !confirm(
        `¿Enviar el presupuesto a ${quote.customerName}? Se numerará y ya no se podrá editar.`,
      )
    ) {
      return;
    }
    this.run(quote, this.service.send(quote.id), (q: Quote) => `Presupuesto ${q.number} enviado.`);
  }

  protected answer(quote: Quote, status: 'Accepted' | 'Rejected'): void {
    this.run(
      quote,
      this.service.changeStatus(quote.id, status),
      () => `Presupuesto ${quote.number} ${status === 'Accepted' ? 'aceptado' : 'rechazado'}.`,
    );
  }

  protected invoice(quote: Quote): void {
    if (
      !confirm(
        `¿Facturar el presupuesto ${quote.number}? Se emitirá la factura y se enviará al cliente.`,
      )
    ) {
      return;
    }
    this.run(
      quote,
      this.service.invoice(quote.id),
      (r: { number: string }) => `Factura ${r.number} emitida.`,
    );
  }

  protected download(quote: Quote): void {
    this.service.downloadPdf(quote.id).subscribe({
      next: (pdf) => {
        const url = URL.createObjectURL(pdf);
        const link = document.createElement('a');
        link.href = url;
        link.download = `presupuesto-${quote.number}.pdf`;
        link.click();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
      },
      error: (err: unknown) => this.error.set(describe(err)),
    });
  }

  private run<T>(quote: Quote, call: Observable<T>, message: (result: T) => string): void {
    this.busy.set(quote.id);
    this.error.set(null);
    call.subscribe({
      next: (result) => {
        this.busy.set(null);
        this.toasts.success(message(result));
        this.load();
      },
      error: (err: unknown) => {
        this.busy.set(null);
        this.error.set(describe(err));
        this.load();
      },
    });
  }

  private recalculate(): void {
    const value = this.form.getRawValue();
    this.totals.set(quoteTotals(value.lines, value.vatRate));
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
      return 'Inicia sesión para ver los presupuestos.';
    case 403:
      return 'Tu usuario no tiene permiso para gestionar presupuestos.';
    case 404:
      return 'El presupuesto ya no existe.';
    case 409:
      return err.error?.detail ?? 'El presupuesto ya no está en un estado que lo permita.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
