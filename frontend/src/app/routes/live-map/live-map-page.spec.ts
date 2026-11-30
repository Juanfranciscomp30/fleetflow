import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { LiveMapPage } from './live-map-page';
import { MapView } from './map-view';
import { ActiveTrip, RouteDetail, RouteSummary, TripPosition } from './tracking.models';
import { TrackingService } from './tracking.service';
import { TripsService } from './trips.service';

describe('LiveMapPage (spec 007, CA-7 y CA-8)', () => {
  const routes: RouteSummary[] = [
    { id: 'r1', name: 'Colegio – mañana', stopCount: 3, vehicleId: 'v1', driverId: 'd1' },
    { id: 'r2', name: 'Trabajadores', stopCount: 2, vehicleId: null, driverId: null },
  ];
  const activeTrip: ActiveTrip = {
    id: 't1',
    routeId: 'r1',
    routeName: 'Colegio – mañana',
    vehicleId: 'v1',
    driverId: 'd1',
    startedAt: '2026-12-01T07:45:00Z',
    passengersOnBoard: 2,
    latitude: 40.41,
    longitude: -3.7,
    positionAt: '2026-12-01T07:46:00Z',
  };
  const routeDetail: RouteDetail = {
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

  let trips: Record<keyof TripsService, ReturnType<typeof vi.fn>>;
  let positions: Subject<TripPosition>;
  let tracking: { positions$: Subject<TripPosition>; connect: ReturnType<typeof vi.fn>; disconnect: ReturnType<typeof vi.fn> };
  let map: Record<keyof MapView, ReturnType<typeof vi.fn>>;
  let fixture: ComponentFixture<LiveMapPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    trips = {
      routes: vi.fn(() => of(routes)),
      route: vi.fn(() => of(routeDetail)),
      activeTrips: vi.fn(() => of([activeTrip])),
      startTrip: vi.fn(() => of({})),
      finishTrip: vi.fn(() => of({})),
    };
    positions = new Subject<TripPosition>();
    tracking = { positions$: positions, connect: vi.fn(() => Promise.resolve()), disconnect: vi.fn(() => Promise.resolve()) };
    map = {
      init: vi.fn(),
      upsertVehicle: vi.fn(),
      removeVehicle: vi.fn(),
      drawRoute: vi.fn(),
      destroy: vi.fn(),
    };

    TestBed.configureTestingModule({
      imports: [LiveMapPage],
      providers: [
        { provide: TripsService, useValue: trips },
        { provide: TrackingService, useValue: tracking },
      ],
    });
    TestBed.overrideComponent(LiveMapPage, { set: { providers: [{ provide: MapView, useValue: map }] } });
    await TestBed.compileComponents();

    fixture = TestBed.createComponent(LiveMapPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  });

  it('CA7_al_cargar_pinta_un_marcador_por_viaje_en_curso_con_ruta_y_pasajeros', () => {
    expect(map.init).toHaveBeenCalledOnce();
    expect(tracking.connect).toHaveBeenCalledOnce();
    expect(trips.activeTrips).toHaveBeenCalled();
    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't1', routeName: 'Colegio – mañana', passengersOnBoard: 2, latitude: 40.41, longitude: -3.7 }),
    );
    expect(map.drawRoute).toHaveBeenCalledWith('r1', routeDetail.stops);
    expect(page.querySelector('.status')?.textContent).toContain('1 en curso');
  });

  it('CA7_mueve_el_marcador_cuando_llega_PositionUpdated_sin_recargar', () => {
    trips.activeTrips.mockClear();
    map.upsertVehicle.mockClear();

    positions.next({
      tripId: 't1',
      routeId: 'r1',
      routeName: 'Colegio – mañana',
      vehicleId: 'v1',
      latitude: 40.42,
      longitude: -3.69,
      at: '2026-12-01T07:47:00Z',
      passengersOnBoard: 3,
      nextStopName: 'Colegio',
    });

    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't1', latitude: 40.42, longitude: -3.69, passengersOnBoard: 3, nextStopName: 'Colegio' }),
    );
    expect(trips.activeTrips).not.toHaveBeenCalled();
  });

  it('CA7_crea_el_marcador_de_un_viaje_nuevo_que_llega_por_SignalR', () => {
    positions.next({
      tripId: 't9',
      routeId: 'r2',
      routeName: 'Trabajadores',
      vehicleId: null,
      latitude: 40.4,
      longitude: -3.71,
      at: '2026-12-01T07:47:00Z',
      passengersOnBoard: 0,
      nextStopName: 'Polígono',
    });
    fixture.detectChanges();

    expect(map.upsertVehicle).toHaveBeenCalledWith(expect.objectContaining({ tripId: 't9', routeName: 'Trabajadores' }));
    expect(page.querySelector('.status')?.textContent).toContain('2 en curso');
  });

  const buttonOf = (routeName: string) =>
    Array.from(page.querySelectorAll<HTMLLIElement>('.routes li'))
      .find((li) => li.textContent?.includes(routeName))!
      .querySelector('button')!;

  it('CA8_iniciar_viaje_llama_a_la_API_y_refresca_el_panel', () => {
    const button = buttonOf('Trabajadores');
    expect(button.textContent).toContain('Iniciar viaje');
    trips.activeTrips.mockReturnValue(of([activeTrip, { ...activeTrip, id: 't2', routeId: 'r2', routeName: 'Trabajadores' }]));

    button.click();
    fixture.detectChanges();

    expect(trips.startTrip).toHaveBeenCalledWith('r2');
    expect(buttonOf('Trabajadores').textContent).toContain('Finalizar');
  });

  it('CA8_finalizar_llama_a_la_API_con_el_viaje_y_quita_el_marcador', () => {
    const button = buttonOf('Colegio – mañana');
    expect(button.textContent).toContain('Finalizar');
    trips.activeTrips.mockReturnValue(of([]));

    button.click();
    fixture.detectChanges();

    expect(trips.finishTrip).toHaveBeenCalledWith('t1');
    expect(map.removeVehicle).toHaveBeenCalledWith('t1');
    expect(buttonOf('Colegio – mañana').textContent).toContain('Iniciar viaje');
  });
});
