import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { BillingProfile } from './billing-profile';

@Injectable({ providedIn: 'root' })
export class ProfileService {
  get(): Observable<BillingProfile | null> { throw new Error('Sin implementar'); }
  save(_p: BillingProfile): Observable<BillingProfile> { throw new Error('Sin implementar'); }
}
