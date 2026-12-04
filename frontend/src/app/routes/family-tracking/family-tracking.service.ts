import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PublicTracking } from './family-tracking.models';

/** Página pública de seguimiento (spec 021). Pendiente de implementar. */
@Injectable({ providedIn: 'root' })
export class FamilyTrackingService {
  get(_token: string): Observable<PublicTracking> {
    throw new Error('Sin implementar');
  }
}
