import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { emptyState, stats } from '../design/page.test-helpers';
import { IncidentSummary } from './incident';
import { IncidentsPage } from './incidents-page';
import { IncidentsService } from './incidents.service';

/** Spec 014, CA-6, CA-7 y CA-8 en Incidencias. */
describe('IncidentsPage: diseño (spec 014)', () => {
  const incident = (id: string, status: IncidentSummary['status']): IncidentSummary => ({
    id,
    type: 'Delay',
    title: `Incidencia ${id}`,
    status,
    vehicleId: null,
    routeId: null,
    reportedBy: 'u1',
    reportedAt: '2026-11-30T08:00:00Z',
  });

  async function render(list: () => unknown): Promise<HTMLElement> {
    await TestBed.configureTestingModule({
      imports: [IncidentsPage],
      providers: [{ provide: IncidentsService, useValue: { list: vi.fn(list), vehicles: vi.fn(() => of([])) } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(IncidentsPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('CA6_mientras carga muestra el esqueleto con role="status"', async () => {
    const page = await render(() => new Subject<IncidentSummary[]>());

    expect(page.querySelector('.skeleton[role="status"]')?.textContent).toContain('Cargando…');
  });

  it('CA7_sin incidencias muestra el estado vacío', async () => {
    const page = await render(() => of([]));

    expect(emptyState(page)).toEqual({
      icon: true,
      title: 'No hay incidencias',
      text: expect.stringContaining('Reportar'),
    });
  });

  it('CA8_resume las abiertas, las en curso y el total del listado', async () => {
    const page = await render(() =>
      of([incident('a', 'Open'), incident('b', 'Open'), incident('c', 'InProgress'), incident('d', 'Resolved')]),
    );

    expect(stats(page)).toEqual([
      ['Abiertas', '2'],
      ['En curso', '1'],
      ['En el listado', '4'],
    ]);
  });
});
