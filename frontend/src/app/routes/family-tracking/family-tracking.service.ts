import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PublicTracking } from './family-tracking.models';

/** Página pública de seguimiento (spec 021): anónima, el token del enlace es la única credencial. */
@Injectable({ providedIn: 'root' })
export class FamilyTrackingService {
  private readonly http = inject(HttpClient);

  get(token: string): Observable<PublicTracking> {
    return this.http.get<PublicTracking>(`/api/public/tracking/${encodeURIComponent(token)}`);
  }
}
