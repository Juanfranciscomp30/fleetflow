import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { RouteDetail } from '../live-map/tracking.models';
import { emptyState } from '../../design/page.test-helpers';
import { DriverPage } from './driver-page';
import { DriverTripsService } from './driver-trips.service';
import { Trip } from './driver.models';

describe('DriverPage (spec 015)', () => {
  const route: RouteDetail = {
    id: 'r1',
    name: 'Colegio – mañana',
    vehicleId: 'v1',
    driverId: 'd1',
    version: 1,
    stops: [
      { id: 's1', order: 1, name: 'Plaza', latitude: 40.41, longitude: -3.7, scheduledTime: '07:45:00' },
      { id: 's2', order: 2, name: 'Colegio', latitude: 40.43, longitude: -3.68, scheduledTime: null },
    ],
  };

  function trip(states: Record<string, string> = {}): Trip {
    return {
      id: 't1',
      routeId: 'r1',
      routeName: route.name,
      vehicleId: 'v1',
      driverId: 'd1',
      status: 'InProgress',
      startedAt: '2026-12-01T07:45:00Z',
      finishedAt: null,
      passengers: [
        { passengerId: 'p1', fullName: 'Lucía', stopId: 's1', stopOrder: 1, state: states['p1'] ?? 'Pending' },
        { passengerId: 'p2', fullName: 'Mario', stopId: 's2', stopOrder: 2, state: states['p2'] ?? 'Pending' },
      ],
    };
  }

  let api: Record<keyof DriverTripsService, ReturnType<typeof vi.fn>>;
  let fixture: ComponentFixture<DriverPage>;
  let page: HTMLElement;

  async function render(): Promise<void> {
    TestBed.configureTestingModule({ imports: [DriverPage], providers: [{ provide: DriverTripsService, useValue: api }] });
    await TestBed.compileComponents();
    fixture = TestBed.createComponent(DriverPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const button = (text: string, scope: ParentNode = page) =>
    Array.from(scope.querySelectorAll('button')).find((b) => b.textContent?.trim() === text) as HTMLButtonElement | undefined;
  const passenger = (name: string) =>
    Array.from(page.querySelectorAll('.passenger')).find((li) => li.textContent?.includes(name)) as HTMLElement;
  const click = async (b: HTMLButtonElement | undefined) => {
    b!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  };

  beforeEach(() => {
    api = {
      myRoutes: vi.fn(() => of([route])),
      currentTrip: vi.fn(() => of(null)),
      start: vi.fn(() => of(trip())),
      record: vi.fn(),
      finish: vi.fn(() => of({ ...trip(), status: 'Finished' })),
    };
  });

  it('CA3_muestra_las_rutas_del_conductor_con_sus_paradas', async () => {
    await render();
    expect(page.querySelector('.route-option')?.textContent).toContain('Colegio – mañana');
    expect(page.querySelector('.route-option')?.textContent).toContain('2 paradas');
  });

  it('CA3_sin_rutas_asignadas_muestra_un_estado_vacio', async () => {
    api.myRoutes.mockReturnValue(of([]));
    await render();
    expect(emptyState(page)?.title).toBe('No tienes rutas asignadas');
  });

  it('CA4_iniciar_viaje_muestra_los_pasajeros_por_parada_pendientes', async () => {
    await render();
    await click(button('Iniciar viaje'));

    expect(api.start).toHaveBeenCalledWith('r1');
    expect(Array.from(page.querySelectorAll('.stop-group h3')).map((h) => h.textContent?.trim())).toEqual(['1 · Plaza', '2 · Colegio']);
    expect(passenger('Lucía').textContent).toContain('Pendiente');
    expect(button('Iniciar viaje')).toBeUndefined();
  });

  it('CA4_si_ya_hay_un_viaje_en_curso_lo_muestra_en_lugar_del_boton', async () => {
    api.currentTrip.mockReturnValue(of(trip({ p1: 'Boarded' })));
    await render();

    expect(api.currentTrip).toHaveBeenCalledWith('r1');
    expect(button('Iniciar viaje')).toBeUndefined();
    expect(passenger('Lucía').textContent).toContain('A bordo');
  });

  it('CA5_sube_y_baja_actualizan_la_lista_y_el_contador', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    api.record.mockReturnValueOnce(of(trip({ p1: 'Boarded' }))).mockReturnValueOnce(of(trip({ p1: 'Alighted' })));
    await render();

    await click(button('Sube', passenger('Lucía')));
    expect(api.record).toHaveBeenCalledWith('t1', 'p1', 'Boarded');
    expect(page.querySelector('.on-board')?.textContent).toContain('1');
    expect(passenger('Lucía').textContent).toContain('A bordo');

    await click(button('Baja', passenger('Lucía')));
    expect(api.record).toHaveBeenLastCalledWith('t1', 'p1', 'Alighted');
    expect(passenger('Lucía').textContent).toContain('Bajó');
    expect(passenger('Lucía').querySelector('button')).toBeNull();
    expect(page.querySelector('.on-board')?.textContent).toContain('0');
  });

  it('CA6_finalizar_vuelve_al_boton_de_iniciar', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    await render();

    await click(button('Finalizar viaje'));

    expect(api.finish).toHaveBeenCalledWith('t1');
    expect(button('Iniciar viaje')).toBeDefined();
    expect(page.querySelector('.passenger')).toBeNull();
  });

  it('CA7_un_error_se_muestra_sin_perder_la_lista', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    api.record.mockReturnValue(
      throwError(() => new HttpErrorResponse({ status: 409, error: { detail: 'El viaje ya está finalizado.' } })),
    );
    await render();

    await click(button('Sube', passenger('Lucía')));

    expect(page.querySelector('[role="alert"]')?.textContent).toContain('El viaje ya está finalizado.');
    expect(passenger('Mario')).toBeTruthy();
  });
});
