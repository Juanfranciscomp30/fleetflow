/** Estado de un presupuesto (QuoteStatus, spec 024). */
export type QuoteStatus = 'Draft' | 'Sent' | 'Accepted' | 'Rejected' | 'Expired' | 'Invoiced';

/** Línea de presupuesto con su importe (QuoteLineDto). */
export interface QuoteLine {
  concept: string;
  quantity: number;
  unitPrice: number;
  amount: number;
}

/** Presupuesto completo (QuoteDto, spec 024). */
export interface Quote {
  id: string;
  number: string | null;
  status: QuoteStatus;
  customerId: string;
  customerName: string;
  serviceDate: string;
  origin: string;
  destination: string;
  passengers: number;
  lines: QuoteLine[];
  vatRate: number;
  subtotal: number;
  vatAmount: number;
  total: number;
  validUntil: string;
  createdAt: string;
  sentAt: string | null;
  invoiceId: string | null;
}

/** Cuerpo de POST/PUT /api/billing/quotes. */
export interface SaveQuote {
  customerId: string;
  serviceDate: string;
  origin: string;
  destination: string;
  passengers: number;
  lines: { concept: string; quantity: number; unitPrice: number }[];
  vatRate: number;
  validUntil: string | null;
}

/** Respuesta de POST /api/billing/quotes/{id}/invoice. */
export interface QuoteInvoiced {
  invoiceId: string;
  number: string;
}

export const STATUS_LABELS: Record<QuoteStatus, string> = {
  Draft: 'Borrador',
  Sent: 'Enviado',
  Accepted: 'Aceptado',
  Rejected: 'Rechazado',
  Expired: 'Caducado',
  Invoiced: 'Facturado',
};

/** Color del chip de estado (tonos de .badge). */
export const STATUS_TONES: Record<QuoteStatus, string | null> = {
  Draft: null,
  Sent: 'info',
  Accepted: 'success',
  Rejected: 'danger',
  Expired: 'warning',
  Invoiced: 'success',
};

/** 2 decimales alejándose de cero, como Math.Round(..., MidpointRounding.AwayFromZero) en el backend. */
function round2(amount: number): number {
  return (Math.sign(amount) * Math.round((Math.abs(amount) + Number.EPSILON) * 100)) / 100;
}

/** Base, IVA y total en vivo (mismo redondeo por línea que el backend). */
export function quoteTotals(
  lines: { quantity: number; unitPrice: number }[],
  vatRate: number,
): { subtotal: number; vatAmount: number; total: number } {
  const subtotal = round2(
    lines.reduce(
      (sum, l) => sum + round2((Number(l.quantity) || 0) * (Number(l.unitPrice) || 0)),
      0,
    ),
  );
  const vatAmount = round2((subtotal * (Number(vatRate) || 0)) / 100);
  return { subtotal, vatAmount, total: round2(subtotal + vatAmount) };
}
