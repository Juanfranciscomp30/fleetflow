import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import {
  AssignRoute,
  CompanyUser,
  Passenger,
  RouteDetail,
  RouteSummary,
  SavePassenger,
  SaveRoute,
  ExpiredVehicleDocument,
  VehicleOption,
} from './route-admin.models';

/** Cliente HTTP de la pantalla Rutas (spec 016): rutas, asignación, pasajeros, vehículos y conductores. */
@Injectable({ providedIn: 'root' })
export class RouteAdminService {
  private readonly http = inject(HttpClient);

  list(): Observable<RouteSummary[]> {
    return this.http.get<RouteSummary[]>('/api/routes');
  }

  get(id: string): Observable<RouteDetail> {
    return this.http.get<RouteDetail>(`/api/routes/${id}`);
  }

  create(body: SaveRoute): Observable<RouteDetail> {
    return this.http.post<RouteDetail>('/api/routes', body);
  }

  update(id: string, body: SaveRoute): Observable<RouteDetail> {
    return this.http.put<RouteDetail>(`/api/routes/${id}`, body);
  }

  assign(id: string, body: AssignRoute): Observable<RouteDetail> {
    return this.http.put<RouteDetail>(`/api/routes/${id}/assignment`, body);
  }

  remove(id: string): Observable<unknown> {
    return this.http.delete(`/api/routes/${id}`);
  }

  passengers(routeId: string): Observable<Passenger[]> {
    return this.http.get<Passenger[]>(`/api/routes/${routeId}/passengers`);
  }

  addPassenger(routeId: string, body: SavePassenger): Observable<Passenger> {
    return this.http.post<Passenger>(`/api/routes/${routeId}/passengers`, body);
  }

  removePassenger(routeId: string, passengerId: string): Observable<unknown> {
    return this.http.delete(`/api/routes/${routeId}/passengers/${passengerId}`);
  }

  vehicles(): Observable<VehicleOption[]> {
    return this.http.get<VehicleOption[]>('/api/fleet/vehicles');
  }

  /** Spec 028: documentos caducados de los autocares (los del conductor no bloquean la asignación). */
  expiredVehicleDocuments(): Observable<ExpiredVehicleDocument[]> {
    return this.http
      .get<(Omit<ExpiredVehicleDocument, 'vehicleId'> & { vehicleId: string | null })[]>(
        '/api/fleet/documents',
        { params: { status: 'Expired' } },
      )
      .pipe(
        map((documents) =>
          documents.flatMap(({ vehicleId, type, expiresOn }) =>
            vehicleId ? [{ vehicleId, type, expiresOn }] : [],
          ),
        ),
      );
  }

  /** Solo los usuarios con rol Driver. */
  drivers(): Observable<CompanyUser[]> {
    return this.http
      .get<CompanyUser[]>('/api/users')
      .pipe(map((users) => users.filter((u) => u.role === 'Driver')));
  }

  /** Genera (o regenera) el enlace de seguimiento para la familia (spec 021): el anterior deja de valer. */
  /** Spec 021; `expiresOn` (spec 028) es el último día del curso en que vale el enlace. */
  trackingLink(
    routeId: string,
    passengerId: string,
  ): Observable<{ url: string; expiresOn?: string }> {
    return this.http.post<{ url: string; expiresOn?: string }>(
      `/api/routes/${routeId}/passengers/${passengerId}/tracking-link`,
      null,
    );
  }
}
