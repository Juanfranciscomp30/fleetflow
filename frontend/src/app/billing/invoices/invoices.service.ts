import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { GenerateInvoicesResult, InvoiceSummary, Period } from './invoice';

/** Cliente HTTP de /api/billing/invoices (spec 004). */
@Injectable({ providedIn: 'root' })
export class InvoicesService {
  private readonly http = inject(HttpClient);

  list(_period?: Period): Observable<InvoiceSummary[]> {
    throw new Error('Sin implementar');
  }

  generate(_period: Period): Observable<GenerateInvoicesResult> {
    throw new Error('Sin implementar');
  }

  downloadPdf(_id: string): Observable<Blob> {
    throw new Error('Sin implementar');
  }
}
