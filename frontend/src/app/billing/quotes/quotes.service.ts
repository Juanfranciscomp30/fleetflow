import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Quote, QuoteInvoiced, QuoteStatus, SaveQuote } from './quote';

/** Cliente HTTP de /api/billing/quotes (spec 024). */
@Injectable({ providedIn: 'root' })
export class QuotesService {
  list(_status?: QuoteStatus): Observable<Quote[]> {
    throw new Error('Sin implementar');
  }

  create(_quote: SaveQuote): Observable<Quote> {
    throw new Error('Sin implementar');
  }

  update(_id: string, _quote: SaveQuote): Observable<Quote> {
    throw new Error('Sin implementar');
  }

  send(_id: string): Observable<Quote> {
    throw new Error('Sin implementar');
  }

  changeStatus(_id: string, _status: 'Accepted' | 'Rejected'): Observable<Quote> {
    throw new Error('Sin implementar');
  }

  invoice(_id: string): Observable<QuoteInvoiced> {
    throw new Error('Sin implementar');
  }

  downloadPdf(_id: string): Observable<Blob> {
    throw new Error('Sin implementar');
  }
}
