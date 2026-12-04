import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ComplianceDocument, DocumentFilter, SaveComplianceDocument } from './compliance-document';

/** Cliente HTTP de /api/fleet/documents (spec 022). */
@Injectable({ providedIn: 'root' })
export class ComplianceDocumentsService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/fleet/documents';

  list(_filter: DocumentFilter = {}): Observable<ComplianceDocument[]> {
    throw new Error('Pendiente de implementar (spec 022)');
  }

  create(_document: SaveComplianceDocument): Observable<ComplianceDocument> {
    throw new Error('Pendiente de implementar (spec 022)');
  }

  update(_id: string, _document: SaveComplianceDocument): Observable<ComplianceDocument> {
    throw new Error('Pendiente de implementar (spec 022)');
  }

  delete(_id: string): Observable<void> {
    throw new Error('Pendiente de implementar (spec 022)');
  }
}
