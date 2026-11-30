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
