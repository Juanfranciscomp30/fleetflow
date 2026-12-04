import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ComplianceDocument, DocumentFilter, SaveComplianceDocument } from './compliance-document';

/** Cliente HTTP de /api/fleet/documents (spec 022). */
@Injectable({ providedIn: 'root' })
export class ComplianceDocumentsService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/fleet/documents';

  /** Documentos de la empresa (Admin y Office), con filtro opcional por estado o vehículo. */
  list(filter: DocumentFilter = {}): Observable<ComplianceDocument[]> {
    let params = new HttpParams();
    if (filter.status) {
      params = params.set('status', filter.status);
    }
    if (filter.vehicleId) {
      params = params.set('vehicleId', filter.vehicleId);
    }
    return this.http.get<ComplianceDocument[]>(this.url, { params });
  }

  /** Documentos del conductor con sesión. */
  mine(): Observable<ComplianceDocument[]> {
    return this.http.get<ComplianceDocument[]>(`${this.url}/mine`);
  }

  create(document: SaveComplianceDocument): Observable<ComplianceDocument> {
    return this.http.post<ComplianceDocument>(this.url, document);
  }

  update(id: string, document: SaveComplianceDocument): Observable<ComplianceDocument> {
    return this.http.put<ComplianceDocument>(`${this.url}/${id}`, document);
  }

  delete(id: string): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}
