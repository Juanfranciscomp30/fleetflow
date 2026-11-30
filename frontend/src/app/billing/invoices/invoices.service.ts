import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { GenerateInvoicesResult, InvoiceSummary, Period } from './invoice';

/** Cliente HTTP de /api/billing/invoices (spec 004). */
@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/billing/invoices';

  /** Facturas de la empresa, más recientes primero. Con periodo, solo las de ese mes. */
  list(period?: Period): Observable<InvoiceSummary[]> {
    const params = period
      ? new HttpParams().set('year', period.year).set('month', period.month)
      : undefined;
    return this.http.get<InvoiceSummary[]>(this.url, { params });
  }

  /** Emite las facturas de un mes cerrado (solo Admin). */
  generate(period: Period): Observable<GenerateInvoicesResult> {
    return this.http.post<GenerateInvoicesResult>(`${this.url}/generate`, period);
  }

  /** PDF de la factura. Se pide con HttpClient (y no con un enlace) para que lleve el token. */
  downloadPdf(id: string): Observable<Blob> {
    return this.http.get(`${this.url}/${id}/pdf`, { responseType: 'blob' });
  }
}
