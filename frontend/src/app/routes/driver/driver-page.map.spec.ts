import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { RouteDetail } from '../live-map/tracking.models';
import { DriverMap, stopPopup } from './driver-map';
import { DRIVER_REFRESH, DriverPage } from './driver-page';
import { DriverTripsService } from './driver-trips.service';
import { Trip } from './driver.models';

describe('DriverPage · mapa en tiempo real (spec 027)', () => {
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
        latitude: 39.47,
        longitude: -0.37,
        scheduledTime: '07:45:00',
      },
      {
        id: 's2',
        order: 2,
        name: 'Colegio',
        latitude: 39.48,
        longitude: -0.4,
        scheduledTime: null,
      },
    ],
  };

  function trip(overrides: Partial<Trip> = {}, states: Record<string, string> = {}): Trip {
    return {
      id: 't1',
      routeId: 'r1',
      routeName: route.name,
      vehicleId: 'v1',
      driverId: 'd1',
      status: 'InProgress',
      startedAt: '2026-12-08T07:45:00Z',
      finishedAt: null,
      passengers: [
        {
          passengerId: 'p1',
          fullName: 'Lucía',
          stopId: 's1',
          stopOrder: 1,
          state: states['p1'] ?? 'Pending',
        },
        {
          passengerId: 'p2',
          fullName: 'Hugo',
          stopId: 's1',
          stopOrder: 1,
          state: states['p2'] ?? 'Pending',
        },
        {
          passengerId: 'p3',
          fullName: 'Mario',
          stopId: 's2',
          stopOrder: 2,
          state: states['p3'] ?? 'Pending',
        },
      ],
      latitude: null,
      longitude: null,
      ...overrides,
    };
  }

  let api: Record<keyof DriverTripsService, ReturnType<typeof vi.fn>>;
  let map: Record<'attach' | 'showRoute' | 'setBus' | 'destroy', ReturnType<typeof vi.fn>>;
  let refresh: Subject<void>;
  let fixture: ComponentFixture<DriverPage>;
  let page: HTMLElement;

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  async function render(): Promise<void> {
    TestBed.configureTestingModule({
      imports: [DriverPage],
      providers: [
        { provide: DriverTripsService, useValue: api },
        { provide: DRIVER_REFRESH, useValue: refresh },
      ],
    });
    TestBed.overrideComponent(DriverPage, {
      add: { providers: [{ provide: DriverMap, useValue: map }] },
    });
    await TestBed.compileComponents();
    fixture = TestBed.createComponent(DriverPage);
    page = fixture.nativeElement as HTMLElement;
    await settle();
  }

  const lastPickups = () => map.showRoute.mock.lastCall?.[2];
  const lastBus = () => map.setBus.mock.lastCall?.[0];

  beforeEach(() => {
    refresh = new Subject<void>();
    map = { attach: vi.fn(), showRoute: vi.fn(), setBus: vi.fn(), destroy: vi.fn() };
    api = {
      myRoutes: vi.fn(() => of([route])),
      currentTrip: vi.fn(() => of(null)),
      start: vi.fn(),
      record: vi.fn(),
      finish: vi.fn(),
    };
  });

  it('CA2_sin_viaje_muestra_el_mapa_con_las_paradas_de_la_ruta', async () => {
    await render();

    const element = page.querySelector('.route-map .map');
    expect(element).not.toBeNull();
    expect(map.attach).toHaveBeenCalledWith(element);
    expect(map.showRoute).toHaveBeenLastCalledWith('r1', route.stops, []);
    expect(lastBus()).toBeNull();
    expect(page.querySelector('.map-legend')?.textContent).toContain('Inicia el viaje');
  });

  it('CA3_cada_parada_indica_quien_queda_por_recoger', async () => {
    api.currentTrip.mockReturnValue(of(trip({}, { p1: 'Boarded' })));
    await render();

    expect(lastPickups()).toEqual([
      { stopId: 's1', names: ['Hugo'] },
      { stopId: 's2', names: ['Mario'] },
    ]);
  });

  it('CA3_la_ficha_de_la_parada_lista_los_nombres_escapados', () => {
    expect(stopPopup(route.stops[0], ['Lucía', '<b>Hugo</b>'])).toBe(
      '<strong>1. Plaza</strong> · 07:45<br>Recoger: Lucía, &lt;b&gt;Hugo&lt;/b&gt;',
    );
    expect(stopPopup(route.stops[1], [])).toBe('<strong>2. Colegio</strong>');
  });

  it('CA4_con_posicion_pinta_el_autobus_y_sin_ella_avisa_de_que_la_espera', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    await render();
    expect(lastBus()).toBeNull();
    expect(page.querySelector('.map-legend')?.textContent).toContain('Esperando la posición');

    api.currentTrip.mockReturnValue(of(trip({ latitude: 39.475, longitude: -0.38 })));
    refresh.next();
    await settle();

    expect(lastBus()).toEqual({ latitude: 39.475, longitude: -0.38 });
    expect(page.querySelector('.map-legend')?.textContent).toContain('Tu autobús');
  });

  it('CA5_cada_vuelta_actualiza_posicion_y_pasajeros_sin_recargar', async () => {
    api.currentTrip.mockReturnValue(of(trip({ latitude: 39.47, longitude: -0.37 })));
    await render();
    expect(api.currentTrip).toHaveBeenCalledTimes(1);

    api.currentTrip.mockReturnValue(
      of(trip({ latitude: 39.48, longitude: -0.39 }, { p1: 'Boarded', p2: 'Boarded' })),
    );
    refresh.next();
    await settle();

    expect(api.currentTrip).toHaveBeenCalledTimes(2);
    expect(lastBus()).toEqual({ latitude: 39.48, longitude: -0.39 });
    expect(lastPickups()).toEqual([
      { stopId: 's1', names: [] },
      { stopId: 's2', names: ['Mario'] },
    ]);
    expect(page.querySelector('.on-board')?.textContent).toContain('2 a bordo');
  });

  it('CA5_sin_viaje_en_curso_no_pide_nada', async () => {
    await render();
    refresh.next();
    await settle();

    expect(api.currentTrip).toHaveBeenCalledTimes(1);
  });

  it('CA5_si_la_oficina_finalizo_el_viaje_pasa_a_sin_viaje', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    await render();

    api.currentTrip.mockReturnValue(of(null));
    refresh.next();
    await settle();

    expect(page.textContent).toContain('No hay ningún viaje en curso');
    expect(lastBus()).toBeNull();
  });

  it('CA5_un_fallo_de_red_en_la_vuelta_no_quita_el_viaje', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    await render();

    api.currentTrip.mockReturnValue(throwError(() => new Error('red')));
    refresh.next();
    await settle();

    expect(page.querySelector('.trip')).not.toBeNull();
    expect(page.querySelector('[role="alert"]')).toBeNull();
  });

  it('CA5_con_una_accion_en_marcha_no_pide_el_viaje', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    const pending = new Subject<Trip>();
    api.record.mockReturnValue(pending);
    await render();

    (
      Array.from(page.querySelectorAll('button')).find(
        (b) => b.textContent?.trim() === 'Sube',
      ) as HTMLButtonElement
    ).click();
    await settle();
    refresh.next();
    await settle();

    expect(api.currentTrip).toHaveBeenCalledTimes(1);
  });

  it('CA5_si_falla_varias_vueltas_seguidas_avisa_de_que_el_mapa_no_esta_al_dia', async () => {
    api.currentTrip.mockReturnValue(of(trip()));
    await render();

    api.currentTrip.mockReturnValue(throwError(() => new Error('red')));
    for (let i = 0; i < 3; i++) {
      refresh.next();
      await settle();
    }
    expect(page.querySelector('.map-stale')?.textContent).toContain('No se ha podido actualizar');

    api.currentTrip.mockReturnValue(of(trip()));
    refresh.next();
    await settle();
    expect(page.querySelector('.map-stale')).toBeNull();
  });
});
