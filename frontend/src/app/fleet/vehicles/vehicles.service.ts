import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { SaveVehicle, Vehicle } from './vehicle';

/** Cliente HTTP de /api/fleet/vehicles (spec 002). */
@Injectable({ providedIn: 'root' })
export class VehiclesService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/fleet/vehicles';

  list(): Observable<Vehicle[]> {
    return this.http.get<Vehicle[]>(this.url);
  }

  create(vehicle: SaveVehicle): Observable<Vehicle> {
    return this.http.post<Vehicle>(this.url, vehicle);
  }

  update(id: string, vehicle: SaveVehicle): Observable<Vehicle> {
    return this.http.put<Vehicle>(`${this.url}/${id}`, vehicle);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}
