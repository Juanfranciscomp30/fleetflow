import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ToastService } from '../design/toast.service';
import { Incident } from './incident';
import { IncidentsPage } from './incidents-page';
import { IncidentsService } from './incidents.service';

/** Spec 017, CA-7: Incidencias confirma con un aviso el reporte y el cambio de estado. */
describe('IncidentsPage: avisos (spec 017)', () => {
  const detail: Incident = {
    id: 'i1',
    type: 'Delay',
    title: 'Atasco',
    status: 'Open',
    vehicleId: 'v1',
    routeId: null,
    reportedBy: 'u1',
    reportedAt: '2026-11-30T08:00:00Z',
    description: null,
    history: [],
    allowedTransitions: ['InProgress'],
  };
  let success: ReturnType<typeof vi.fn>;
  let page: HTMLElement;
  let fixture: ReturnType<typeof TestBed.createComponent<IncidentsPage>>;

  beforeEach(async () => {
    success = vi.fn();
    await TestBed.configureTestingModule({
      imports: [IncidentsPage],
      providers: [
        {
          provide: IncidentsService,
          useValue: {
            list: vi.fn(() => of([detail])),
            vehicles: vi.fn(() => of([{ id: 'v1', plate: '1111AAA', brand: 'Mercedes', model: 'Tourismo', seats: 55 }])),
            get: vi.fn(() => of(detail)),
            report: vi.fn(() => of(detail)),
            changeStatus: vi.fn(() => of({ ...detail, status: 'InProgress', allowedTransitions: [] })),
          },
        },
        { provide: ToastService, useValue: { success, error: vi.fn() } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(IncidentsPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  const set = (name: string, value: string) => {
    const el = page.querySelector<HTMLInputElement | HTMLSelectElement>(`[name="${name}"]`)!;
    el.value = value;
    el.dispatchEvent(new Event(el instanceof HTMLSelectElement ? 'change' : 'input'));
  };
  const click = (text: string) =>
    Array.from(page.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === text)!
      .click();

  it('CA7_avisa al reportar una incidencia', () => {
    set('type', 'Delay');
    set('title', 'Atasco');
    set('vehicleId', 'v1');
    click('Reportar');

    expect(success).toHaveBeenCalledWith('Incidencia reportada.');
  });

  it('CA7_avisa al cambiar el estado', async () => {
    click('Ver');
    await fixture.whenStable();
    click('Pasar a En curso');

    expect(success).toHaveBeenCalledWith('Incidencia pasada a En curso.');
  });
});
