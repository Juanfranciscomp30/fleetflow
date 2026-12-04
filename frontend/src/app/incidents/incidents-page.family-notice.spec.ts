import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { Incident, IncidentSummary } from './incident';
import { IncidentsPage } from './incidents-page';
import { IncidentsService } from './incidents.service';

describe('IncidentsPage · aviso a las familias (spec 025, CA-8)', () => {
  const delay: Incident = {
    id: 'i1',
    type: 'Delay',
    title: 'Atasco en la V-21',
    status: 'InProgress',
    vehicleId: null,
    routeId: 'r1',
    reportedBy: 'office-1',
    reportedAt: '2026-12-04T07:30:00Z',
    description: null,
    history: [],
    allowedTransitions: ['Resolved'],
  };

  let service: Record<string, ReturnType<typeof vi.fn>>;
  let fixture: ComponentFixture<IncidentsPage>;
  let page: HTMLElement;

  async function openDetail(detail: Incident): Promise<void> {
    const summary: IncidentSummary = { ...detail };
    service = {
      list: vi.fn(() => of([summary])),
      get: vi.fn(() => of(detail)),
      report: vi.fn(),
      changeStatus: vi.fn(),
      vehicles: vi.fn(() => of([])),
      sendFamilyNotice: vi.fn(() => of({ recipients: 2 })),
    };
    TestBed.configureTestingModule({
      imports: [IncidentsPage],
      providers: [{ provide: IncidentsService, useValue: service }],
    });
    fixture = TestBed.createComponent(IncidentsPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    click('Ver');
    await fixture.whenStable();
  }

  const detail = () => page.querySelector<HTMLElement>('aside.detail');

  const buttons = () =>
    Array.from(detail()?.querySelectorAll('button') ?? []).map((b) => b.textContent?.trim());

  const click = (text: string, scope: ParentNode = page) => {
    Array.from(scope.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === text)!
      .click();
  };

  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement | HTMLTextAreaElement>(`[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  it('CA8_spec025_un retraso con ruta tiene el botón Avisar a las familias con mensaje y minutos', async () => {
    await openDetail(delay);

    expect(buttons()).toContain('Avisar a las familias');
    expect(detail()!.querySelector('[name="noticeMessage"]')).not.toBeNull();
    expect(detail()!.querySelector('[name="noticeDelay"]')).not.toBeNull();
  });

  it('CA8_spec025_una avería con ruta también lo tiene', async () => {
    await openDetail({ ...delay, type: 'Breakdown', status: 'Open', allowedTransitions: ['InProgress', 'Closed'] });

    expect(buttons()).toContain('Avisar a las familias');
  });

  it('CA8_spec025_sin ruta, de otro tipo, resuelta o para el conductor no hay botón', async () => {
    for (const incident of [
      { ...delay, routeId: null, vehicleId: 'v1' },
      { ...delay, type: 'Passenger' as const },
      { ...delay, status: 'Resolved' as const, allowedTransitions: ['Closed' as const] },
      { ...delay, allowedTransitions: [] },
    ]) {
      TestBed.resetTestingModule();
      await openDetail(incident);
      expect(buttons()).not.toContain('Avisar a las familias');
    }
  });

  it('CA8_spec025_envía el mensaje y los minutos y dice Avisadas N familias', async () => {
    await openDetail(delay);
    type('noticeMessage', 'Retraso por tráfico en la V-21');
    type('noticeDelay', '20');
    click('Avisar a las familias', detail()!);
    await fixture.whenStable();

    expect(service['sendFamilyNotice']).toHaveBeenCalledWith('i1', {
      message: 'Retraso por tráfico en la V-21',
      delayMinutes: 20,
    });
    expect(detail()!.textContent).toContain('Avisadas 2 familias');
  });

  it('CA8_spec025_no envía un mensaje de menos de 10 caracteres', async () => {
    await openDetail(delay);
    type('noticeMessage', 'Tarde');
    click('Avisar a las familias', detail()!);
    await fixture.whenStable();

    expect(service['sendFamilyNotice']).not.toHaveBeenCalled();
  });

  it('CA8_spec025_explica el antirráfaga (429)', async () => {
    await openDetail(delay);
    service['sendFamilyNotice'].mockReturnValue(throwError(() => new HttpErrorResponse({ status: 429 })));
    type('noticeMessage', 'Retraso por tráfico en la V-21');
    click('Avisar a las familias', detail()!);
    await fixture.whenStable();

    expect(page.textContent).toContain('15 minutos');
  });
});
