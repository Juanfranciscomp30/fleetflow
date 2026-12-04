import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { PWA_ENVIRONMENT } from '../../pwa/pwa-environment';
import { RouteDetail } from '../live-map/tracking.models';
import { DriverPositionApi, GEOLOCATION } from './driver-location.service';
import { DriverPage } from './driver-page';
import { DriverTripsService } from './driver-trips.service';
import { Trip } from './driver.models';

/** Spec 020: Mi ruta sin conexión (CA-8) y compartir la ubicación del móvil (CA-11). */
describe('DriverPage: PWA (spec 020)', () => {
  const route: RouteDetail = {
    id: 'r1',
    name: 'Colegio – mañana',
    vehicleId: 'v1',
    driverId: 'd1',
    version: 1,
    stops: [
      { id: 's1', order: 1, name: 'Plaza', latitude: 40.41, longitude: -3.7, scheduledTime: null },
    ],
  };
  const other: RouteDetail = { ...route, id: 'r2', name: 'Trabajadores' };

  function trip(id = 't1', routeId = 'r1', state = 'Pending'): Trip {
    return {
      id,
      routeId,
      routeName: route.name,
      vehicleId: 'v1',
      driverId: 'd1',
      status: 'InProgress',
      startedAt: '2026-12-01T07:45:00Z',
      finishedAt: null,
      passengers: [{ passengerId: 'p1', fullName: 'Lucía', stopId: 's1', stopOrder: 1, state }],
    };
  }

  let api: Record<keyof DriverTripsService, ReturnType<typeof vi.fn>>;
  let positions: { send: ReturnType<typeof vi.fn> };
  let geo: {
    watchPosition: ReturnType<typeof vi.fn>;
    clearWatch: ReturnType<typeof vi.fn>;
    getCurrentPosition: ReturnType<typeof vi.fn>;
    success?: PositionCallback;
    failure?: PositionErrorCallback;
  };
  let online: boolean;
  let fixture: ComponentFixture<DriverPage>;
  let page: HTMLElement;

  async function render(geolocation: unknown = geo): Promise<void> {
    TestBed.configureTestingModule({
      imports: [DriverPage],
      providers: [
        { provide: DriverTripsService, useValue: api },
        { provide: DriverPositionApi, useValue: positions },
        { provide: GEOLOCATION, useValue: geolocation },
        {
          provide: PWA_ENVIRONMENT,
          useValue: {
            userAgent: '',
            maxTouchPoints: 0,
            isStandalone: () => false,
            onLine: () => online,
            reload: vi.fn(),
          },
        },
      ],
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
  const toggle = () => page.querySelector<HTMLInputElement>('input[role="switch"]');
  const flip = async () => {
    toggle()!.click();
    await settle();
  };
  const fix = (latitude: number, timestamp: number, accuracy = 8): GeolocationPosition =>
    ({
      coords: { latitude, longitude: -3.7, accuracy },
      timestamp,
    }) as unknown as GeolocationPosition;
  const goOffline = async () => {
    online = false;
    window.dispatchEvent(new Event('offline'));
    await settle();
  };
  const goOnline = async () => {
    online = true;
    window.dispatchEvent(new Event('online'));
    await settle();
  };

  beforeEach(() => {
    online = true;
    api = {
      myRoutes: vi.fn(() => of([route, other])),
      currentTrip: vi.fn(() => of(trip())),
      start: vi.fn(() => of(trip())),
      record: vi.fn(() => of(trip('t1', 'r1', 'Boarded'))),
      finish: vi.fn(() => of({ ...trip(), status: 'Finished' })),
    };
    positions = { send: vi.fn(() => of(undefined)) };
    geo = {
      watchPosition: vi.fn((success: PositionCallback, failure: PositionErrorCallback) => {
        geo.success = success;
        geo.failure = failure;
        return 42;
      }),
      clearWatch: vi.fn(),
      getCurrentPosition: vi.fn(),
    };
  });

  afterEach(async () => {
    // Deja el navegador "con conexión" para los siguientes tests.
    online = true;
    window.dispatchEvent(new Event('online'));
  });

  describe('CA-8 sin conexión', () => {
    it('CA8_sin_conexion_se_ve_el_viaje_pero_los_botones_estan_desactivados_con_el_motivo', async () => {
      await render();
      await goOffline();

      expect(page.textContent).toContain('Lucía');
      expect(button('Sube')!.disabled).toBe(true);
      expect(button('Finalizar viaje')!.disabled).toBe(true);
      expect(page.querySelector('.offline-note')?.textContent?.trim()).toBe(
        'Necesitas conexión para registrar cambios',
      );
    });

    it('CA8_sin_conexion_tampoco_se_puede_iniciar_un_viaje', async () => {
      api.currentTrip.mockReturnValue(of(null));
      await render();
      await goOffline();

      expect(button('Iniciar viaje')!.disabled).toBe(true);
      expect(page.querySelector('.offline-note')).not.toBeNull();
    });

    it('CA8_al_volver_la_conexion_vuelve_a_consultar_el_viaje_y_reactiva_los_botones', async () => {
      await render();
      await goOffline();
      api.currentTrip.mockClear();
      api.currentTrip.mockReturnValue(of(trip('t1', 'r1', 'Boarded')));

      await goOnline();

      expect(api.currentTrip).toHaveBeenCalledWith('r1');
      expect(button('Baja')!.disabled).toBe(false);
      expect(page.querySelector('.offline-note')).toBeNull();
    });

    it('CA8_con_conexion_los_botones_funcionan_como_siempre', async () => {
      await render();
      expect(button('Sube')!.disabled).toBe(false);
      expect(page.querySelector('.offline-note')).toBeNull();
    });
  });

  describe('CA-11 compartir ubicación', () => {
    it('CA11_con_viaje_en_curso_hay_un_interruptor_apagado', async () => {
      await render();

      expect(toggle()).not.toBeNull();
      expect(toggle()!.checked).toBe(false);
      expect(toggle()!.closest('label')?.textContent).toContain('Compartir mi ubicación');
      expect(geo.watchPosition).not.toHaveBeenCalled();
    });

    it('CA11_sin_viaje_en_curso_o_sin_geolocalizacion_no_hay_interruptor', async () => {
      api.currentTrip.mockReturnValue(of(null));
      await render();
      expect(toggle()).toBeNull();

      TestBed.resetTestingModule();
      api.currentTrip.mockReturnValue(of(trip()));
      await render(null);
      expect(toggle()).toBeNull();
    });

    it('CA11_al_encenderlo_vigila_con_alta_precision_y_envia_como_mucho_una_posicion_cada_10_s', async () => {
      await render();
      await flip();

      expect(geo.watchPosition).toHaveBeenCalledWith(
        expect.any(Function),
        expect.any(Function),
        expect.objectContaining({ enableHighAccuracy: true }),
      );

      geo.success!(fix(40.41, Date.parse('2026-12-01T07:50:00Z')));
      geo.success!(fix(40.411, Date.parse('2026-12-01T07:50:04Z')));
      geo.success!(fix(40.412, Date.parse('2026-12-01T07:50:10Z')));
      await settle();

      expect(positions.send).toHaveBeenCalledTimes(2);
      expect(positions.send).toHaveBeenNthCalledWith(1, 't1', {
        latitude: 40.41,
        longitude: -3.7,
        accuracyMeters: 8,
        at: '2026-12-01T07:50:00.000Z',
      });
      expect(positions.send).toHaveBeenLastCalledWith(
        't1',
        expect.objectContaining({ latitude: 40.412 }),
      );
      expect(toggle()!.checked).toBe(true);
      expect(page.querySelector('.location-status')?.textContent).toContain('Ubicación compartida');
    });

    it('CA11_si_deniega_el_permiso_se_apaga_y_explica_que_revise_los_permisos', async () => {
      await render();
      await flip();

      geo.failure!({
        code: 1,
        message: 'denied',
        PERMISSION_DENIED: 1,
        POSITION_UNAVAILABLE: 2,
        TIMEOUT: 3,
      } as GeolocationPositionError);
      await settle();

      expect(toggle()!.checked).toBe(false);
      expect(geo.clearWatch).toHaveBeenCalledWith(42);
      expect(page.querySelector('.location-error')?.textContent?.trim()).toBe(
        'No se pudo obtener tu ubicación. Revisa los permisos del navegador.',
      );
    });

    it('CA11_sin_conexion_no_envia_ni_acumula_y_al_volver_envia_solo_la_siguiente', async () => {
      await render();
      await flip();
      await goOffline();

      geo.success!(fix(40.41, 1_000));
      geo.success!(fix(40.42, 20_000));
      expect(positions.send).not.toHaveBeenCalled();

      await goOnline();
      expect(positions.send).not.toHaveBeenCalled();
      geo.success!(fix(40.43, 40_000));

      expect(positions.send).toHaveBeenCalledOnce();
      expect(positions.send).toHaveBeenCalledWith(
        't1',
        expect.objectContaining({ latitude: 40.43 }),
      );
    });

    it('CA11_al_apagarlo_deja_de_vigilar', async () => {
      await render();
      await flip();
      await flip();

      expect(geo.clearWatch).toHaveBeenCalledWith(42);
      expect(toggle()!.checked).toBe(false);
    });

    it('CA11_al_finalizar_el_viaje_deja_de_vigilar_y_no_envia_mas', async () => {
      await render();
      await flip();

      button('Finalizar viaje')!.click();
      await settle();

      expect(geo.clearWatch).toHaveBeenCalledWith(42);
      geo.success!(fix(40.41, 99_000));
      expect(positions.send).not.toHaveBeenCalled();
    });

    it('CA11_al_cambiar_de_ruta_deja_de_vigilar', async () => {
      await render();
      await flip();

      page.querySelectorAll<HTMLButtonElement>('.route-option')[1].click();
      await settle();

      expect(geo.clearWatch).toHaveBeenCalledWith(42);
    });

    it('CA11_al_salir_de_la_pantalla_deja_de_vigilar', async () => {
      await render();
      await flip();

      fixture.destroy();

      expect(geo.clearWatch).toHaveBeenCalledWith(42);
    });

    it('CA11_si_la_API_responde_404_se_apaga_y_vuelve_a_consultar_el_viaje', async () => {
      await render();
      await flip();
      positions.send.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 404 })));
      api.myRoutes.mockClear();
      api.currentTrip.mockClear();
      api.currentTrip.mockReturnValue(of(null));

      geo.success!(fix(40.41, 1_000));
      await settle();

      expect(geo.clearWatch).toHaveBeenCalledWith(42);
      expect(api.myRoutes).toHaveBeenCalled();
      expect(api.currentTrip).toHaveBeenCalledWith('r1');
      expect(button('Iniciar viaje')).toBeDefined();
    });

    it('CA11_una_perdida_de_senal_temporal_no_apaga_el_interruptor', async () => {
      await render();
      await flip();

      geo.failure!({
        code: 3,
        message: 'timeout',
        PERMISSION_DENIED: 1,
        POSITION_UNAVAILABLE: 2,
        TIMEOUT: 3,
      } as GeolocationPositionError);
      geo.failure!({
        code: 2,
        message: 'unavailable',
        PERMISSION_DENIED: 1,
        POSITION_UNAVAILABLE: 2,
        TIMEOUT: 3,
      } as GeolocationPositionError);
      await settle();

      expect(toggle()!.checked).toBe(true);
      expect(geo.clearWatch).not.toHaveBeenCalled();
      expect(page.querySelector('.location-error')).toBeNull();
      geo.success!(fix(40.41, 1_000));
      expect(positions.send).toHaveBeenCalledOnce();
    });

    it('CA11_si_falla_la_consulta_del_viaje_al_reconectar_sigue_compartiendo', async () => {
      await render();
      await flip();
      await goOffline();
      api.currentTrip.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));

      await goOnline();

      expect(button('Reintentar')).toBeDefined();
      expect(geo.clearWatch).not.toHaveBeenCalled();
      expect(toggle()).toBeNull();
    });
  });
});
