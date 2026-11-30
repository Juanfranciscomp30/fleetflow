import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { VehiclesService } from '../fleet/vehicles/vehicles.service';
import { Incident, IncidentSummary } from './incident';
import { IncidentsPage } from './incidents-page';
import { IncidentsService } from './incidents.service';

describe('IncidentsPage (spec 005, CA-13)', () => {
  const summaries: IncidentSummary[] = [
    { id: 'i2', type: 'Delay', title: 'Atasco en la A-7', status: 'InProgress', vehicleId: null, routeId: 'r1', reportedBy: 'office-1', reportedAt: '2026-11-30T10:00:00Z' },
    { id: 'i1', type: 'Breakdown', title: 'Pinchazo', status: 'Open', vehicleId: 'v1', routeId: null, reportedBy: 'driver-1', reportedAt: '2026-11-30T09:00:00Z' },
  ];

  const detail: Incident = {
    ...summaries[0],
    description: 'Retención de 20 minutos',
    history: [{ from: 'Open', to: 'InProgress', comment: 'Avisado el colegio', changedBy: 'office-1', changedAt: '2026-11-30T10:05:00Z' }],
    allowedTransitions: ['Resolved'],
  };

  let service: {
    list: ReturnType<typeof vi.fn>;
    get: ReturnType<typeof vi.fn>;
    report: ReturnType<typeof vi.fn>;
    changeStatus: ReturnType<typeof vi.fn>;
  };
  let vehicles: { list: ReturnType<typeof vi.fn> };
  let fixture: ComponentFixture<IncidentsPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    service = {
      list: vi.fn(() => of(summaries)),
      get: vi.fn(() => of(detail)),
      report: vi.fn(() => of(detail)),
      changeStatus: vi.fn(() => of({ ...detail, status: 'Resolved', allowedTransitions: ['Closed', 'InProgress'] })),
    };
    vehicles = { list: vi.fn(() => of([{ id: 'v1', plate: '1234ABC', brand: 'Irizar', model: 'i6', seats: 55 }])) };

    await TestBed.configureTestingModule({
      imports: [IncidentsPage],
      providers: [
        { provide: IncidentsService, useValue: service },
        { provide: VehiclesService, useValue: vehicles },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(IncidentsPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  const rows = () =>
    Array.from(page.querySelectorAll('tbody tr')).map((tr) =>
      Array.from(tr.querySelectorAll('td'))
        .slice(1, 4)
        .map((td) => td.textContent?.trim()),
    );

  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement | HTMLTextAreaElement>(`[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  const select = (name: string, value: string) => {
    const element = page.querySelector<HTMLSelectElement>(`select[name="${name}"]`)!;
    element.value = value;
    element.dispatchEvent(new Event('change'));
  };

  const buttons = (scope: ParentNode = page) => Array.from(scope.querySelectorAll('button')).map((b) => b.textContent?.trim());

  const click = (text: string, scope: ParentNode = page) => {
    Array.from(scope.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === text)!
      .click();
  };

  it('CA13_muestra una tabla con tipo, título y estado en español', () => {
    expect(rows()).toEqual([
      ['Retraso', 'Atasco en la A-7', 'En curso'],
      ['Avería', 'Pinchazo', 'Abierta'],
    ]);
  });

  it('CA13_filtra por estado', async () => {
    select('statusFilter', 'Open');
    await fixture.whenStable();

    expect(service.list).toHaveBeenLastCalledWith('Open');
  });

  it('CA13_reporta una incidencia y recarga el listado', async () => {
    select('type', 'Breakdown');
    type('title', 'Pinchazo en la rueda');
    type('description', 'Parada del colegio');
    select('vehicleId', 'v1');
    click('Reportar');
    await fixture.whenStable();

    expect(service.report).toHaveBeenCalledWith({
      type: 'Breakdown',
      title: 'Pinchazo en la rueda',
      description: 'Parada del colegio',
      vehicleId: 'v1',
      routeId: null,
    });
    expect(service.list).toHaveBeenCalledTimes(2);
  });

  it('CA13_no reporta sin título ni vehículo o ruta', async () => {
    select('type', 'Breakdown');
    click('Reportar');
    await fixture.whenStable();

    expect(service.report).not.toHaveBeenCalled();
  });

  it('CA13_el formulario sigue funcionando si no se pueden cargar los vehículos (conductor)', async () => {
    vehicles.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 403 })));
    fixture = TestBed.createComponent(IncidentsPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();

    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(rows().length).toBe(2);
  });

  it('CA13_el detalle muestra el historial y solo los botones de las transiciones válidas', async () => {
    click('Ver', page.querySelectorAll('tbody tr')[0]);
    await fixture.whenStable();

    expect(service.get).toHaveBeenCalledWith('i2');
    const panel = page.querySelector('.detail')!;
    expect(panel.textContent).toContain('Retención de 20 minutos');
    expect(panel.textContent).toContain('Avisado el colegio');
    expect(buttons(panel).filter((b) => b?.startsWith('Pasar a'))).toEqual(['Pasar a Resuelta']);
  });

  it('CA13_cambia de estado con comentario y recarga', async () => {
    click('Ver', page.querySelectorAll('tbody tr')[0]);
    await fixture.whenStable();

    type('comment', 'Tráfico normalizado');
    click('Pasar a Resuelta', page.querySelector('.detail')!);
    await fixture.whenStable();

    expect(service.changeStatus).toHaveBeenCalledWith('i2', 'Resolved', 'Tráfico normalizado');
    expect(service.list).toHaveBeenCalledTimes(2);
    expect(buttons(page.querySelector('.detail')!).filter((b) => b?.startsWith('Pasar a'))).toEqual(['Pasar a Cerrada', 'Pasar a En curso']);
  });

  it('CA13_avisa si la transición ya no es válida (409)', async () => {
    service.changeStatus.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));
    click('Ver', page.querySelectorAll('tbody tr')[0]);
    await fixture.whenStable();

    type('comment', 'Hecho');
    click('Pasar a Resuelta', page.querySelector('.detail')!);
    await fixture.whenStable();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain('ya no permite ese cambio');
  });
});
