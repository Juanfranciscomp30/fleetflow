import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ActiveTrip } from './active-trip';

@Injectable({ providedIn: 'root' })
export class HomeService {
  activeTrips(): Observable<ActiveTrip[]> {
    throw new Error('Sin implementar');
  }
}
