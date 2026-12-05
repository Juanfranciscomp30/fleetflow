import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Quote, QuoteInvoiced, QuoteStatus, SaveQuote } from './quote';

/** Cliente HTTP de /api/billing/quotes (spec 024). */
@Injectable({ providedIn: 'root' })
export class QuotesService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/billing/quotes';

  /** Presupuestos de la empresa, del más reciente al más antiguo. Con estado, solo los de ese estado. */
  list(status?: QuoteStatus): Observable<Quote[]> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<Quote[]>(this.url, { params });
  }

  create(quote: SaveQuote): Observable<Quote> {
    return this.http.post<Quote>(this.url, quote);
  }

  /** Solo en borrador. */
  update(id: string, quote: SaveQuote): Observable<Quote> {
    return this.http.put<Quote>(`${this.url}/${id}`, quote);
  }

  /** Numera, genera el PDF y lo envía por correo al cliente. */
  send(id: string): Observable<Quote> {
    return this.http.post<Quote>(`${this.url}/${id}/send`, null);
  }

  /** Anota la respuesta del cliente. */
  changeStatus(id: string, status: 'Accepted' | 'Rejected'): Observable<Quote> {
    return this.http.post<Quote>(`${this.url}/${id}/status`, { status });
  }

  /** Convierte un presupuesto aceptado en factura. */
  invoice(id: string): Observable<QuoteInvoiced> {
    return this.http.post<QuoteInvoiced>(`${this.url}/${id}/invoice`, null);
  }

  /** PDF del presupuesto enviado. Con HttpClient para que lleve el token. */
  downloadPdf(id: string): Observable<Blob> {
    return this.http.get(`${this.url}/${id}/pdf`, { responseType: 'blob' });
  }
}
