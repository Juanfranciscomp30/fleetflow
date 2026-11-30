import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, Observable, of, throwError } from 'rxjs';
import { BillingProfile } from './billing-profile';

/** Cliente HTTP de /api/billing/profile (spec 004, pantalla en la spec 018). */
@Injectable({ providedIn: 'root' })
export class ProfileService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/billing/profile';

  /** Datos fiscales de la empresa; null si aún no se han dado de alta (404). */
  get(): Observable<BillingProfile | null> {
    return this.http
      .get<BillingProfile>(this.url)
      .pipe(
        catchError((err: unknown) =>
          err instanceof HttpErrorResponse && err.status === 404 ? of(null) : throwError(() => err),
        ),
      );
  }

  /** Solo Admin. */
  save(profile: BillingProfile): Observable<BillingProfile> {
    return this.http.put<BillingProfile>(this.url, profile);
  }
}
