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

/** Base, IVA y total en vivo (mismo redondeo que el backend). */
export function quoteTotals(
  _lines: { quantity: number; unitPrice: number }[],
  _vatRate: number,
): { subtotal: number; vatAmount: number; total: number } {
  throw new Error('Sin implementar');
}
