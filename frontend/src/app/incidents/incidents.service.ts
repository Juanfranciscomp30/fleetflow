import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Incident, IncidentStatus, IncidentSummary, ReportIncident } from './incident';

/** Cliente HTTP de /api/incidents (spec 005). */
@Injectable({ providedIn: 'root' })
export class IncidentsService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/incidents';

  list(status?: IncidentStatus | null): Observable<IncidentSummary[]> {
    throw new Error('Sin implementar');
  }

  get(id: string): Observable<Incident> {
    throw new Error('Sin implementar');
  }

  report(incident: ReportIncident): Observable<Incident> {
    throw new Error('Sin implementar');
  }

  changeStatus(id: string, status: IncidentStatus, comment: string | null): Observable<Incident> {
    throw new Error('Sin implementar');
  }
}
