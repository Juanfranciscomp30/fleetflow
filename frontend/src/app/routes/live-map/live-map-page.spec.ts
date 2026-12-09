import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { of, Subject, throwError } from 'rxjs';
import { LIVE_MAP_REFRESH, LiveMapPage } from './live-map-page';
import { MapView } from './map-view';
import { ActiveTrip, RouteDetail, RouteSummary, TripPosition } from './tracking.models';
import { TrackingService, TrackingState } from './tracking.service';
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
      {
        id: 's1',
        order: 1,
        name: 'Plaza',
        latitude: 40.41,
        longitude: -3.7,
        scheduledTime: '07:45:00',
      },
      {
        id: 's2',
        order: 2,
        name: 'Colegio',
        latitude: 40.43,
        longitude: -3.68,
        scheduledTime: null,
      },
    ],
  };

  let trips: Record<keyof TripsService, ReturnType<typeof vi.fn>>;
  let positions: Subject<TripPosition>;
  let tracking: {
    positions$: Subject<TripPosition>;
    reconnected$: Subject<void>;
    state: WritableSignal<TrackingState>;
    connect: ReturnType<typeof vi.fn>;
    disconnect: ReturnType<typeof vi.fn>;
  };
  let refresh: Subject<void>;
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
    refresh = new Subject<void>();
    tracking = {
      positions$: positions,
      reconnected$: new Subject<void>(),
      state: signal<TrackingState>('disconnected'),
      connect: vi.fn(() => {
        tracking.state.set('connected');
        return Promise.resolve();
      }),
      disconnect: vi.fn(() => Promise.resolve()),
    };
    map = {
      init: vi.fn(),
      upsertVehicle: vi.fn(),
      removeVehicle: vi.fn(),
      drawRoute: vi.fn(),
      removeRoute: vi.fn(),
      destroy: vi.fn(),
    };

    TestBed.configureTestingModule({
      imports: [LiveMapPage],
      providers: [
        { provide: TripsService, useValue: trips },
        { provide: TrackingService, useValue: tracking },
        { provide: LIVE_MAP_REFRESH, useValue: refresh },
      ],
    });
    TestBed.overrideComponent(LiveMapPage, {
      set: { providers: [{ provide: MapView, useValue: map }] },
    });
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
      expect.objectContaining({
        tripId: 't1',
        routeName: 'Colegio – mañana',
        passengersOnBoard: 2,
        latitude: 40.41,
        longitude: -3.7,
      }),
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
      expect.objectContaining({
        tripId: 't1',
        latitude: 40.42,
        longitude: -3.69,
        passengersOnBoard: 3,
        nextStopName: 'Colegio',
      }),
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

    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't9', routeName: 'Trabajadores' }),
    );
    expect(page.querySelector('.status')?.textContent).toContain('2 en curso');
  });

  const buttonOf = (routeName: string) =>
    Array.from(page.querySelectorAll<HTMLLIElement>('.routes li'))
      .find((li) => li.textContent?.includes(routeName))!
      .querySelector('button')!;

  it('CA8_iniciar_viaje_llama_a_la_API_y_refresca_el_panel', () => {
    const button = buttonOf('Trabajadores');
    expect(button.textContent).toContain('Iniciar viaje');
    trips.activeTrips.mockReturnValue(
      of([activeTrip, { ...activeTrip, id: 't2', routeId: 'r2', routeName: 'Trabajadores' }]),
    );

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

  const positionOf = (
    tripId: string,
    routeId = 'r1',
    extra: Partial<TripPosition> = {},
  ): TripPosition => ({
    tripId,
    routeId,
    routeName: 'Colegio – mañana',
    vehicleId: 'v1',
    latitude: 40.42,
    longitude: -3.69,
    at: '2026-12-01T07:47:00Z',
    passengersOnBoard: 3,
    nextStopName: 'Colegio',
    ...extra,
  });

  it('CA7_pide_la_ruta_una_sola_vez_aunque_lleguen_muchas_posiciones', () => {
    positions.next(positionOf('t1'));
    positions.next(positionOf('t1'));
    refresh.next();

    expect(trips.route).toHaveBeenCalledOnce();
  });

  it('CA7_sin_siguiente_parada_conocida_no_dice_fin_de_ruta_y_al_recargar_conserva_la_de_SignalR', () => {
    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't1', nextStopName: undefined }),
    );

    positions.next(positionOf('t1', 'r1', { nextStopName: 'Colegio' }));
    map.upsertVehicle.mockClear();
    refresh.next();

    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't1', nextStopName: 'Colegio' }),
    );
  });

  it('CA7_la_recarga_periodica_quita_el_viaje_que_finaliza_otro_usuario_y_su_ruta', () => {
    trips.activeTrips.mockReturnValue(of([]));

    refresh.next();
    fixture.detectChanges();

    expect(map.removeVehicle).toHaveBeenCalledWith('t1');
    expect(map.removeRoute).toHaveBeenCalledWith('r1');
    expect(page.querySelector('.status')?.textContent).toContain('0 en curso');
  });

  it('CA7_ignora_posiciones_tardias_de_un_viaje_finalizado', () => {
    trips.activeTrips.mockReturnValue(of([]));
    buttonOf('Colegio – mañana').click();
    map.upsertVehicle.mockClear();

    positions.next(positionOf('t1'));
    fixture.detectChanges();

    expect(map.upsertVehicle).not.toHaveBeenCalled();
    expect(page.querySelector('.status')?.textContent).toContain('0 en curso');
    expect(buttonOf('Colegio – mañana').textContent).toContain('Iniciar viaje');
  });

  it('CA7_una_recarga_antigua_que_responde_tarde_no_pisa_a_la_nueva', () => {
    const slow = new Subject<ActiveTrip[]>();
    trips.activeTrips.mockReturnValueOnce(slow).mockReturnValueOnce(of([]));

    refresh.next();
    refresh.next();
    slow.next([activeTrip]);
    slow.complete();
    fixture.detectChanges();

    expect(page.querySelector('.status')?.textContent).toContain('0 en curso');
  });

  it('CA7_el_estado_en_directo_sigue_a_la_conexion_y_permite_reconectar', () => {
    expect(page.querySelector('.status')?.textContent).toContain('En directo');

    tracking.state.set('disconnected');
    fixture.detectChanges();
    expect(page.querySelector('.status')?.textContent).toContain('Sin conexión');

    const reconnect = Array.from(page.querySelectorAll('button')).find((b) =>
      b.textContent?.includes('Reconectar'),
    );
    expect(reconnect).toBeTruthy();
    tracking.connect.mockClear();
    reconnect!.click();
    expect(tracking.connect).toHaveBeenCalledOnce();
  });

  it('CA8_terminar_una_accion_no_reactiva_el_boton_de_otra_ruta_en_curso', () => {
    trips.startTrip.mockReturnValue(new Subject());
    buttonOf('Trabajadores').click();
    fixture.detectChanges();
    expect(buttonOf('Trabajadores').disabled).toBe(true);

    buttonOf('Colegio – mañana').click();
    fixture.detectChanges();

    expect(trips.finishTrip).toHaveBeenCalledWith('t1');
    expect(buttonOf('Trabajadores').disabled).toBe(true);
  });

  it('CA7_una_recarga_pedida_antes_no_quita_un_viaje_nuevo_que_llega_por_SignalR', () => {
    const slow = new Subject<ActiveTrip[]>();
    trips.activeTrips.mockReturnValueOnce(slow);

    refresh.next();
    positions.next(positionOf('t9', 'r2', { routeName: 'Trabajadores' }));
    slow.next([activeTrip]);
    slow.complete();
    map.upsertVehicle.mockClear();
    positions.next(positionOf('t9', 'r2', { routeName: 'Trabajadores', latitude: 40.5 }));
    fixture.detectChanges();

    expect(map.removeVehicle).not.toHaveBeenCalledWith('t9');
    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't9', latitude: 40.5 }),
    );
    expect(page.querySelector('.status')?.textContent).toContain('2 en curso');
  });

  it('CA7_recarga_los_viajes_cuando_SignalR_se_reconecta_solo', () => {
    trips.activeTrips.mockClear();

    tracking.reconnected$.next();

    expect(trips.activeTrips).toHaveBeenCalledOnce();
  });

  it('CA8_si_la_API_responde_409_recarga_el_panel_y_mantiene_el_mensaje', () => {
    trips.startTrip.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));
    trips.activeTrips.mockReturnValue(
      of([activeTrip, { ...activeTrip, id: 't2', routeId: 'r2', routeName: 'Trabajadores' }]),
    );

    buttonOf('Trabajadores').click();
    fixture.detectChanges();

    expect(buttonOf('Trabajadores').textContent).toContain('Finalizar');
    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'ya tiene un viaje en curso',
    );
  });

  it('CA5_spec028_si_el_autocar_tiene_documentacion_caducada_muestra_el_detalle_de_la_API', () => {
    const detail =
      'El autocar 5678LMN no puede salir: tiene la documentación caducada (seguro del 01/12/2026). Renueva el documento en Flota.';
    trips.startTrip.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { title: 'Documentación caducada', detail },
          }),
      ),
    );

    buttonOf('Trabajadores').click();
    fixture.detectChanges();

    expect(page.querySelector('[role="alert"]')?.textContent?.trim()).toBe(detail);
  });

  it('CA8_tras_iniciar_el_boton_sigue_desactivado_hasta_que_la_recarga_trae_el_viaje', () => {
    const slow = new Subject<ActiveTrip[]>();
    trips.activeTrips.mockReturnValueOnce(slow);

    buttonOf('Trabajadores').click();
    fixture.detectChanges();
    expect(buttonOf('Trabajadores').disabled).toBe(true);

    slow.next([activeTrip, { ...activeTrip, id: 't2', routeId: 'r2', routeName: 'Trabajadores' }]);
    slow.complete();
    fixture.detectChanges();
    expect(buttonOf('Trabajadores').disabled).toBe(false);
    expect(buttonOf('Trabajadores').textContent).toContain('Finalizar');
  });

  it('CA8_la_recarga_periodica_no_borra_el_mensaje_de_error_de_una_accion', () => {
    trips.startTrip.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));
    buttonOf('Trabajadores').click();

    refresh.next();
    fixture.detectChanges();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'ya tiene un viaje en curso',
    );
  });

  it('CA7_mientras_conecta_o_se_reconecta_dice_conectando', () => {
    tracking.state.set('reconnecting');
    fixture.detectChanges();

    expect(page.querySelector('.status')?.textContent).toContain('Conectando');
    expect(
      Array.from(page.querySelectorAll('button')).some((b) =>
        b.textContent?.includes('Reconectar'),
      ),
    ).toBe(false);
  });

  it('CA7_una_recarga_pedida_antes_no_retrasa_la_posicion_ni_los_pasajeros_de_SignalR', () => {
    const slow = new Subject<ActiveTrip[]>();
    trips.activeTrips.mockReturnValueOnce(slow);

    refresh.next();
    positions.next(
      positionOf('t1', 'r1', { latitude: 40.45, longitude: -3.66, passengersOnBoard: 5 }),
    );
    map.upsertVehicle.mockClear();
    slow.next([activeTrip]);
    slow.complete();

    expect(map.upsertVehicle).toHaveBeenLastCalledWith(
      expect.objectContaining({
        tripId: 't1',
        latitude: 40.45,
        longitude: -3.66,
        passengersOnBoard: 5,
      }),
    );
  });

  it('CA7_si_falla_la_ruta_no_se_pide_en_cada_posicion_sino_en_la_siguiente_recarga', () => {
    const t9 = { ...activeTrip, id: 't9', routeId: 'r2', routeName: 'Trabajadores' };
    trips.route.mockImplementation((id: string) =>
      id === 'r2' ? throwError(() => new HttpErrorResponse({ status: 500 })) : of(routeDetail),
    );
    const r2Requests = () => trips.route.mock.calls.filter(([id]) => id === 'r2').length;

    positions.next(positionOf('t9', 'r2'));
    positions.next(positionOf('t9', 'r2'));
    positions.next(positionOf('t9', 'r2'));
    expect(r2Requests()).toBe(1);

    trips.activeTrips.mockReturnValue(of([activeTrip, t9]));
    refresh.next();
    expect(r2Requests()).toBe(2);
  });

  it('CA8_al_finalizar_con_exito_quita_el_viaje_aunque_llegue_una_posicion_antes_de_recargar', () => {
    const slow = new Subject<ActiveTrip[]>();
    trips.activeTrips.mockReturnValueOnce(slow);

    buttonOf('Colegio – mañana').click();
    positions.next(positionOf('t1'));
    slow.next([]);
    slow.complete();
    fixture.detectChanges();

    expect(map.removeVehicle).toHaveBeenCalledWith('t1');
    expect(page.querySelector('.status')?.textContent).toContain('0 en curso');
    expect(buttonOf('Colegio – mañana').textContent).toContain('Iniciar viaje');
  });

  it('CA8_un_403_al_operar_no_dice_que_no_puedes_ver_el_mapa', () => {
    trips.startTrip.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 403 })));

    buttonOf('Trabajadores').click();
    fixture.detectChanges();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'No tienes permiso para iniciar o finalizar viajes',
    );
  });

  it('CA13_spec020_el_origen_de_la_posicion_llega_al_marcador', () => {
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
      source: 'Device',
    });

    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't1', source: 'Device' }),
    );
  });

  it('CA13_spec020_al_cargar_usa_el_origen_de_la_ultima_posicion_de_la_API', async () => {
    trips.activeTrips.mockReturnValue(of([{ ...activeTrip, positionSource: 'Device' }]));
    map.upsertVehicle.mockClear();

    refresh.next();
    await fixture.whenStable();

    expect(map.upsertVehicle).toHaveBeenCalledWith(
      expect.objectContaining({ tripId: 't1', source: 'Device' }),
    );
  });
});
