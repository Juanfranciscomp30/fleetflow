/** Fila del listado de facturas (InvoiceSummaryDto en el backend, spec 004). */
export interface InvoiceSummary {
  id: string;
  number: string;
  year: number;
  month: number;
  customerId: string;
  customerName: string;
  total: number;
  issuedAt: string;
}

/** Resultado de POST /api/billing/invoices/generate. */
export interface GenerateInvoicesResult {
  created: number;
  skipped: number;
}

/** Periodo de facturación (mes de 1 a 12). */
export interface Period {
  year: number;
  month: number;
}

export const MONTHS = [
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
export function formatEuros(amount: number): string {
  const [integer, decimals] = Math.abs(amount).toFixed(2).split('.');
  const grouped = integer.replace(/\B(?=(\d{3})+(?!\d))/g, '.');
  return `${amount < 0 ? '-' : ''}${grouped},${decimals}`;
}

/** Último mes cerrado en hora de Madrid (la del servidor): el que factura el job del día 1. */
export function previousMonthInMadrid(now: Date): Period {
  const parts = new Intl.DateTimeFormat('en-US', {
    timeZone: 'Europe/Madrid',
    year: 'numeric',
    month: 'numeric',
  }).formatToParts(now);
  const year = Number(parts.find((p) => p.type === 'year')!.value);
  const month = Number(parts.find((p) => p.type === 'month')!.value);
  return month === 1 ? { year: year - 1, month: 12 } : { year, month: month - 1 };
}

/** { 2026, 10 } → "octubre 2026". */
export function label(period: Period): string {
  return `${MONTHS[period.month - 1]} ${period.year}`;
}
