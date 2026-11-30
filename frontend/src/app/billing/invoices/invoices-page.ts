import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { InvoiceSummary, Period } from './invoice';
import { InvoicesService } from './invoices.service';

const MONTHS = [
  'enero',
  'febrero',
  'marzo',
  'abril',
  'mayo',
  'junio',
  'julio',
  'agosto',
  'septiembre',
  'octubre',
  'noviembre',
  'diciembre',
];

/** 1430.5 → "1.430,50". A mano: Intl en es-ES no agrupa los miles de 4 cifras y depende del navegador. */
function formatEuros(amount: number): string {
  const [integer, decimals] = Math.abs(amount).toFixed(2).split('.');
  const grouped = integer.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return `${amount < 0 ? '-' : ''}${grouped},${decimals}`;
}

/** Pantalla de Facturas: listado por periodo, descarga del PDF y facturación del mes anterior (spec 004, CA-14). */
@Component({
  selector: 'app-invoices-page',
  templateUrl: './invoices-page.html',
  styleUrl: './invoices-page.scss',
})
export class InvoicesPage implements OnInit {
  private readonly service = inject(InvoicesService);

  protected readonly invoices = signal<InvoiceSummary[]>([]);
  protected readonly loading = signal(true);
  protected readonly generating = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly notice = signal<string | null>(null);
  protected readonly period = signal<Period | null>(null);

  /** Último mes cerrado: el que factura el job del día 1. */
  protected readonly previousMonth = computed<Period>(() => {
    const now = new Date();
    const date = new Date(now.getFullYear(), now.getMonth() - 1, 1);
    return { year: date.getFullYear(), month: date.getMonth() + 1 };
  });

  protected readonly previousMonthLabel = computed(() => label(this.previousMonth()));

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.service.list(this.period() ?? undefined).subscribe({
      next: (invoices) => {
        this.invoices.set(invoices);
        this.loading.set(false);
      },
      error: (err: unknown) => {
        this.error.set(describe(err));
        this.loading.set(false);
      },
    });
  }

  /** El input type="month" da "AAAA-MM"; vacío quita el filtro. */
  protected filter(value: string): void {
    const match = /^(\d{4})-(\d{2})$/.exec(value);
    this.period.set(match ? { year: Number(match[1]), month: Number(match[2]) } : null);
    this.error.set(null);
    this.load();
  }

  protected generate(): void {
    const period = this.previousMonth();
    if (
      !confirm(`¿Emitir las facturas de ${label(period)}? Se enviarán por correo a cada cliente.`)
    ) {
      return;
    }

    this.generating.set(true);
    this.error.set(null);
    this.notice.set(null);
    this.service.generate(period).subscribe({
      next: (result) => {
        this.generating.set(false);
        this.notice.set(
          result.created === 0
            ? `No había nada nuevo que facturar en ${label(period)}.`
            : `${result.created} ${result.created === 1 ? 'factura emitida' : 'facturas emitidas'} de ${label(period)}.`,
        );
        this.load();
      },
      error: (err: unknown) => {
        this.generating.set(false);
        this.error.set(describe(err));
      },
    });
  }

  protected download(invoice: InvoiceSummary): void {
    this.service.downloadPdf(invoice.id).subscribe({
      next: (pdf) => {
        const url = URL.createObjectURL(pdf);
        const link = document.createElement('a');
        link.href = url;
        link.download = `factura-${invoice.number}.pdf`;
        link.click();
        URL.revokeObjectURL(url);
      },
      error: (err: unknown) => this.error.set(describe(err)),
    });
  }

  protected periodOf(invoice: InvoiceSummary): string {
    return `${String(invoice.month).padStart(2, '0')}/${invoice.year}`;
  }

  protected money(amount: number): string {
    return `${formatEuros(amount)} €`;
  }
}

function label(period: Period): string {
  return `${MONTHS[period.month - 1]} ${period.year}`;
}

/** Traduce los errores de la API (ProblemDetails) a un mensaje para la oficina. */
function describe(err: unknown): string {
  if (!(err instanceof HttpErrorResponse)) {
    return 'Error inesperado.';
  }

  switch (err.status) {
    case 400:
      return 'Ese mes todavía no se puede facturar: solo se facturan meses cerrados.';
    case 401:
      return 'Inicia sesión para ver las facturas.';
    case 403:
      return 'Solo un administrador puede lanzar la facturación.';
    case 404:
      return 'La factura ya no existe.';
    case 409:
      return 'Faltan los datos fiscales de la empresa: complétalos antes de facturar.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
