import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Incident, ReportIncident } from './incident';
import { IncidentsService } from './incidents.service';

describe('IncidentsService (spec 005, CA-13)', () => {
  let service: IncidentsService;
  let http: HttpTestingController;

  const incident: Incident = {
    id: 'i1',
    type: 'Breakdown',
    title: 'Pinchazo',
    description: null,
    status: 'Open',
    vehicleId: 'v1',
    routeId: null,
    reportedBy: 'driver-1',
    reportedAt: '2026-11-30T09:00:00Z',
    history: [],
    allowedTransitions: ['InProgress', 'Closed'],
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(IncidentsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CA13_lista con GET /api/incidents sin filtro', async () => {
    const result = firstValueFrom(service.list());

    http.expectOne({ method: 'GET', url: '/api/incidents' }).flush([incident]);

    expect(await result).toEqual([incident]);
  });

  it('CA13_filtra por estado con ?status=', async () => {
    const result = firstValueFrom(service.list('Open'));

    http.expectOne({ method: 'GET', url: '/api/incidents?status=Open' }).flush([]);

    expect(await result).toEqual([]);
  });

  it('CA13_carga los vehículos para reportar con GET /api/incidents/vehicles', async () => {
    const result = firstValueFrom(service.vehicles());

    http.expectOne({ method: 'GET', url: '/api/incidents/vehicles' }).flush([]);

    expect(await result).toEqual([]);
  });

  it('CA13_pide el detalle con GET /api/incidents/{id}', async () => {
    const result = firstValueFrom(service.get('i1'));

    http.expectOne({ method: 'GET', url: '/api/incidents/i1' }).flush(incident);

    expect(await result).toEqual(incident);
  });

  it('CA13_reporta con POST y sin tenantId en el cuerpo', async () => {
    const body: ReportIncident = { type: 'Breakdown', title: 'Pinchazo', description: null, vehicleId: 'v1', routeId: null };
    const result = firstValueFrom(service.report(body));

    const req = http.expectOne({ method: 'POST', url: '/api/incidents' });
    expect(req.request.body).toEqual(body);
    expect(req.request.body).not.toHaveProperty('tenantId');
    req.flush(incident);

    expect(await result).toEqual(incident);
  });

  it('CA13_cambia de estado con POST /api/incidents/{id}/status', async () => {
    const result = firstValueFrom(service.changeStatus('i1', 'Resolved', 'Rueda cambiada'));

    const req = http.expectOne({ method: 'POST', url: '/api/incidents/i1/status' });
    expect(req.request.body).toEqual({ status: 'Resolved', comment: 'Rueda cambiada' });
    req.flush({ ...incident, status: 'Resolved' });

    expect((await result).status).toBe('Resolved');
  });
});
