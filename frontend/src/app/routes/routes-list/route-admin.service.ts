import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  AssignRoute,
  CompanyUser,
  Passenger,
  RouteDetail,
  RouteSummary,
  SavePassenger,
  SaveRoute,
  VehicleOption,
} from './route-admin.models';

/** Cliente HTTP de la pantalla Rutas (spec 016): rutas, asignación, pasajeros, vehículos y conductores. */
@Injectable({ providedIn: 'root' })
export class RouteAdminService {
  private readonly http = inject(HttpClient);

  list(): Observable<RouteSummary[]> {
    throw new Error('pendiente');
  }

  get(_id: string): Observable<RouteDetail> {
    throw new Error('pendiente');
  }

  create(_body: SaveRoute): Observable<RouteDetail> {
    throw new Error('pendiente');
  }

  update(_id: string, _body: SaveRoute): Observable<RouteDetail> {
    throw new Error('pendiente');
  }

  assign(_id: string, _body: AssignRoute): Observable<RouteDetail> {
    throw new Error('pendiente');
  }

  remove(_id: string): Observable<unknown> {
    throw new Error('pendiente');
  }

  passengers(_routeId: string): Observable<Passenger[]> {
    throw new Error('pendiente');
  }

  addPassenger(_routeId: string, _body: SavePassenger): Observable<Passenger> {
    throw new Error('pendiente');
  }

  removePassenger(_routeId: string, _passengerId: string): Observable<unknown> {
    throw new Error('pendiente');
  }

  vehicles(): Observable<VehicleOption[]> {
    throw new Error('pendiente');
  }

  /** Solo los usuarios con rol Driver. */
  drivers(): Observable<CompanyUser[]> {
    void this.http;
    throw new Error('pendiente');
  }
}
