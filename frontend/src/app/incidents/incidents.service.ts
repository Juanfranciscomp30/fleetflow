import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Vehicle } from '../fleet/vehicles/vehicle';
import {
  FamilyNotice,
  FamilyNoticeSent,
  Incident,
  IncidentStatus,
  IncidentSummary,
  ReportIncident,
} from './incident';

/** Cliente HTTP de /api/incidents (spec 005). */
@Injectable({ providedIn: 'root' })
export class IncidentsService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/incidents';

  list(status?: IncidentStatus | null): Observable<IncidentSummary[]> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<IncidentSummary[]>(this.url, { params });
  }

  /** Vehículos activos de la empresa para el desplegable (también para el conductor, que no gestiona la flota). */
  vehicles(): Observable<Vehicle[]> {
    return this.http.get<Vehicle[]>(`${this.url}/vehicles`);
  }

  get(id: string): Observable<Incident> {
    return this.http.get<Incident>(`${this.url}/${id}`);
  }

  report(incident: ReportIncident): Observable<Incident> {
    return this.http.post<Incident>(this.url, incident);
  }

  changeStatus(id: string, status: IncidentStatus, comment: string | null): Observable<Incident> {
    return this.http.post<Incident>(`${this.url}/${id}/status`, { status, comment });
  }

  /** Avisa a las familias de la ruta de la incidencia (spec 025). */
  sendFamilyNotice(id: string, notice: FamilyNotice): Observable<FamilyNoticeSent> {
    return this.http.post<FamilyNoticeSent>(`${this.url}/${id}/family-notice`, notice);
  }
}
