import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { RouteDetail } from '../live-map/tracking.models';
import { DriverPage } from './driver-page';
import { DriverTripsService } from './driver-trips.service';
import { INSPECTION_ITEMS, Trip } from './driver.models';

describe('DriverPage · revisión de salida (spec 023)', () => {
  const route: RouteDetail = {
    id: 'r1',
    name: 'Colegio – mañana',
    vehicleId: 'v1',
    driverId: 'd1',
    version: 1,
    stops: [
      {
        id: 's1',
        order: 1,
        name: 'Plaza',
        latitude: 40.41,
        longitude: -3.7,
        scheduledTime: '07:45:00',
      },
    ],
  };

  const trip = (inspectionStatus: string): Trip => ({
    id: 't1',
    routeId: 'r1',
    routeName: route.name,
    vehicleId: 'v1',
    driverId: 'd1',
    status: 'InProgress',
    startedAt: '2026-12-04T07:45:00Z',
    finishedAt: null,
    passengers: [
      { passengerId: 'p1', fullName: 'Lucía', stopId: 's1', stopOrder: 1, state: 'Pending' },
    ],
    inspectionStatus,
  });

  let api: Record<keyof DriverTripsService, ReturnType<typeof vi.fn>>;
  let fixture: ComponentFixture<DriverPage>;
  let page: HTMLElement;

  async function render(): Promise<void> {
    TestBed.configureTestingModule({
      imports: [DriverPage],
      providers: [{ provide: DriverTripsService, useValue: api }],
    });
    await TestBed.compileComponents();
    fixture = TestBed.createComponent(DriverPage);
    page = fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const button = (text: string) =>
    Array.from(page.querySelectorAll('button')).find((b) => b.textContent?.trim() === text) as
      HTMLButtonElement | undefined;
  const item = (label: string) =>
    Array.from(page.querySelectorAll<HTMLElement>('.inspection-item')).find((li) =>
      li.textContent?.includes(label),
    ) as HTMLElement;
  const toggle = (label: string) =>
    item(label).querySelector<HTMLInputElement>('input[role="switch"]')!;

  beforeEach(() => {
    api = {
      myRoutes: vi.fn(() => of([route])),
      currentTrip: vi.fn(() => of(null)),
      start: vi.fn(() => of(trip('Ok'))),
      record: vi.fn(),
      finish: vi.fn(),
    };
  });

  it('CA8_iniciar_viaje_muestra_los_8_puntos_como_interruptores_en_ok', async () => {
    await render();

    button('Iniciar viaje')!.click();
    await settle();

    const switches = Array.from(
      page.querySelectorAll<HTMLInputElement>('.inspection-item input[role="switch"]'),
    );
    expect(switches.length).toBe(8);
    expect(switches.every((s) => s.checked)).toBe(true);
    expect(
      Array.from(page.querySelectorAll('.inspection-item .label')).map((l) =>
        l.textContent?.trim(),
      ),
    ).toEqual([
      'Luces',
      'Neumáticos',
      'Frenos',
      'Retrovisores',
      'Limpieza',
      'Extintor',
      'Botiquín',
      'Cinturones',
    ]);
    expect(page.querySelector('.inspection-item textarea')).toBeNull();
    expect(api.start).not.toHaveBeenCalled();
  });

  it('CA8_marcar_un_fallo_pide_la_nota_y_confirmar_inicia_el_viaje_y_avisa_del_taller', async () => {
    api.start.mockReturnValue(of(trip('WithFailures')));
    await render();
    button('Iniciar viaje')!.click();
    await settle();

    toggle('Neumáticos').click();
    await settle();

    const note = item('Neumáticos').querySelector('textarea')!;
    expect(note).not.toBeNull();
    expect(button('Confirmar y salir')!.disabled).toBe(true);

    note.value = 'rueda trasera baja';
    note.dispatchEvent(new Event('input'));
    await settle();
    button('Confirmar y salir')!.click();
    await settle();

    expect(api.start).toHaveBeenCalledWith('r1', {
      items: INSPECTION_ITEMS.map((i) =>
        i.key === 'tires'
          ? { key: 'tires', ok: false, note: 'rueda trasera baja' }
          : { key: i.key, ok: true },
      ),
    });
    expect(page.querySelector('.passenger')?.textContent).toContain('Lucía');
    expect(page.querySelector('[role="status"].workshop-notice')?.textContent?.trim()).toBe(
      'Se ha avisado al taller',
    );
  });

  it('CA8_sin_fallos_no_hay_aviso_del_taller', async () => {
    await render();
    button('Iniciar viaje')!.click();
    await settle();
    button('Confirmar y salir')!.click();
    await settle();

    expect(api.start).toHaveBeenCalledTimes(1);
    expect(page.querySelector('.workshop-notice')).toBeNull();
  });
});
