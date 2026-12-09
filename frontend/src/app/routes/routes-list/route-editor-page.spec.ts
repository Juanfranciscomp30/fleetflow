import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of, Subject, throwError } from 'rxjs';
import { Passenger, RouteDetail } from './route-admin.models';
import { RouteAdminService } from './route-admin.service';
import { RouteEditorPage } from './route-editor-page';
import { StopsMap } from './stops-map';

describe('RouteEditorPage (spec 016, CA-2 a CA-6)', () => {
  const route: RouteDetail = {
    id: 'r1',
    name: 'Colegio – mañana',
    vehicleId: null,
    driverId: null,
    version: 7,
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
        name: 'Parque',
        latitude: 40.42,
        longitude: -3.69,
        scheduledTime: null,
      },
      {
        id: 's3',
        order: 3,
        name: 'Colegio',
        latitude: 40.43,
        longitude: -3.68,
        scheduledTime: null,
      },
    ],
  };
  const passengers: Passenger[] = [
    { id: 'p1', routeId: 'r1', fullName: 'Lucía', stopId: 's1', stopOrder: 1, stopName: 'Plaza' },
    { id: 'p2', routeId: 'r1', fullName: 'Mario', stopId: 's3', stopOrder: 3, stopName: 'Colegio' },
  ];

  let api: Record<keyof RouteAdminService, ReturnType<typeof vi.fn>>;
  let map: {
    init: ReturnType<typeof vi.fn>;
    setStops: ReturnType<typeof vi.fn>;
    destroy: ReturnType<typeof vi.fn>;
  };
  let clickMap: (lat: number, lng: number) => void;
  let navigate: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<RouteEditorPage>;
  let page: HTMLElement;

  async function render(id: string | null): Promise<void> {
    TestBed.configureTestingModule({
      imports: [RouteEditorPage],
      providers: [
        provideRouter([]),
        { provide: RouteAdminService, useValue: api },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap(id ? { id } : {}) } },
        },
      ],
    });
    TestBed.overrideComponent(RouteEditorPage, {
      set: { providers: [{ provide: StopsMap, useValue: map }] },
    });
    navigate = vi
      .spyOn(TestBed.inject(Router), 'navigate')
      .mockResolvedValue(true) as unknown as ReturnType<typeof vi.fn>;
    fixture = TestBed.createComponent(RouteEditorPage);
    page = fixture.nativeElement as HTMLElement;
    await settle();
  }

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const button = (text: string, scope: ParentNode = page) =>
    Array.from(scope.querySelectorAll('button')).find((b) => b.textContent?.trim() === text) as
      HTMLButtonElement | undefined;
  const stops = () => Array.from(page.querySelectorAll<HTMLElement>('.stop'));
  const stop = (i: number) => stops()[i];
  const type = async (input: HTMLInputElement | HTMLSelectElement, value: string) => {
    input.value = value;
    input.dispatchEvent(new Event(input instanceof HTMLSelectElement ? 'change' : 'input'));
    await settle();
  };
  const nameInput = () => page.querySelector<HTMLInputElement>('#route-name')!;
  const alert = () => page.querySelector('[role="alert"]')?.textContent ?? '';

  beforeEach(() => {
    api = {
      list: vi.fn(),
      get: vi.fn(() => of(route)),
      create: vi.fn((body) => of({ ...route, id: 'r9', name: body.name, version: 1 })),
      update: vi.fn((_id, body) => of({ ...route, name: body.name, version: 8 })),
      assign: vi.fn((_id, body) => of({ ...route, ...body, version: 9 })),
      remove: vi.fn(() => of(null)),
      passengers: vi.fn(() => of(passengers)),
      addPassenger: vi.fn((_id, body) =>
        of({ id: 'p3', routeId: 'r1', stopOrder: 2, stopName: 'Parque', ...body }),
      ),
      removePassenger: vi.fn(() => of(null)),
      trackingLink: vi.fn(() => of({ url: '/seguimiento/abc' })),
      vehicles: vi.fn(() => of([{ id: 'v1', plate: '1234ABC' }])),
      expiredVehicleDocuments: vi.fn(() => of([])),
      drivers: vi.fn(() =>
        of([{ id: 'u2', email: 'c@x.es', fullName: 'Carlos Ruiz', role: 'Driver' }]),
      ),
    };
    map = {
      init: vi.fn(
        (_el: HTMLElement, onClick: (lat: number, lng: number) => void) => (clickMap = onClick),
      ),
      setStops: vi.fn(),
      destroy: vi.fn(),
    };
  });

  it('CA2_cada_pinchazo_en_el_mapa_anade_una_parada_y_guardar_crea_la_ruta', async () => {
    await render(null);
    expect(button('Guardar')!.disabled).toBe(true);

    await type(nameInput(), 'Excursión');
    clickMap(40.4, -3.7);
    await settle();
    expect(button('Guardar')!.disabled).toBe(true);
    clickMap(40.5, -3.6);
    await settle();

    expect(stops().map((s) => s.querySelector<HTMLInputElement>('.stop-name')!.value)).toEqual([
      'Parada 1',
      'Parada 2',
    ]);
    expect(map.setStops).toHaveBeenLastCalledWith([
      expect.objectContaining({ name: 'Parada 1', latitude: 40.4, longitude: -3.7 }),
      expect.objectContaining({ name: 'Parada 2', latitude: 40.5, longitude: -3.6 }),
    ]);
    await type(stop(0).querySelector<HTMLInputElement>('.stop-name')!, 'Plaza Mayor');
    await type(stop(0).querySelector<HTMLInputElement>('.stop-time')!, '08:15');

    button('Guardar')!.click();
    await settle();

    expect(api.create).toHaveBeenCalledWith({
      name: 'Excursión',
      stops: [
        { name: 'Plaza Mayor', latitude: 40.4, longitude: -3.7, scheduledTime: '08:15' },
        { name: 'Parada 2', latitude: 40.5, longitude: -3.6, scheduledTime: null },
      ],
    });
    expect(navigate).toHaveBeenCalledWith(['/rutas', 'r9']);
  });

  it('CA2_guardar_desactivado_si_una_parada_queda_sin_nombre', async () => {
    await render('r1');
    expect(button('Guardar')!.disabled).toBe(false);

    await type(stop(1).querySelector<HTMLInputElement>('.stop-name')!, '  ');

    expect(button('Guardar')!.disabled).toBe(true);
  });

  it('CA3_renombrar_reordenar_y_quitar_paradas_envia_el_nuevo_orden_con_ids_y_version', async () => {
    await render('r1');
    expect(nameInput().value).toBe('Colegio – mañana');

    await type(nameInput(), 'Colegio – tarde');
    button('Bajar', stop(0))!.click(); // Parque, Plaza, Colegio
    await settle();
    button('Quitar', stop(0))!.click(); // Plaza, Colegio
    await settle();
    button('Subir', stop(1))!.click(); // Colegio, Plaza
    await settle();
    button('Guardar')!.click();
    await settle();

    expect(api.update).toHaveBeenCalledWith('r1', {
      name: 'Colegio – tarde',
      version: 7,
      stops: [
        { id: 's3', name: 'Colegio', latitude: 40.43, longitude: -3.68, scheduledTime: null },
        { id: 's1', name: 'Plaza', latitude: 40.41, longitude: -3.7, scheduledTime: '07:45' },
      ],
    });
  });

  it('CA3_tras_guardar_usa_la_version_nueva', async () => {
    await render('r1');
    button('Guardar')!.click();
    await settle();
    button('Guardar')!.click();
    await settle();

    expect(api.update.mock.calls[1][1].version).toBe(8);
  });

  it('CA3_un_409_muestra_el_mensaje_sin_perder_los_cambios_y_ofrece_recargar', async () => {
    api.update.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { detail: 'Otra persona ha cambiado esta ruta mientras la editabas.' },
          }),
      ),
    );
    await render('r1');
    await type(nameInput(), 'Colegio – tarde');

    button('Guardar')!.click();
    await settle();

    expect(alert()).toContain('Otra persona ha cambiado esta ruta');
    expect(nameInput().value).toBe('Colegio – tarde');
    api.get.mockReturnValue(of({ ...route, name: 'Colegio – nuevo', version: 10 }));
    button('Recargar')!.click();
    await settle();
    expect(nameInput().value).toBe('Colegio – nuevo');
    expect(alert()).toBe('');
  });

  it('CA3_un_400_muestra_sus_errores', async () => {
    api.update.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: { errors: { 'Stops[1].Name': ['El nombre de la parada es obligatorio.'] } },
          }),
      ),
    );
    await render('r1');

    button('Guardar')!.click();
    await settle();

    expect(alert()).toContain('El nombre de la parada es obligatorio.');
  });

  it('CA4_asigna_vehiculo_y_conductor_y_toma_la_version_nueva', async () => {
    await render('r1');
    const vehicle = page.querySelector<HTMLSelectElement>('#vehicle')!;
    const driver = page.querySelector<HTMLSelectElement>('#driver')!;
    expect(Array.from(driver.options).map((o) => o.textContent?.trim())).toEqual([
      'Sin asignar',
      'Carlos Ruiz',
    ]);

    await type(vehicle, 'v1');
    await type(driver, 'u2');
    button('Asignar')!.click();
    await settle();
    expect(api.assign).toHaveBeenCalledWith('r1', { vehicleId: 'v1', driverId: 'u2', version: 7 });

    await type(driver, '');
    button('Asignar')!.click();
    await settle();
    expect(api.assign).toHaveBeenLastCalledWith('r1', {
      vehicleId: 'v1',
      driverId: null,
      version: 9,
    });
  });

  it('CA5_lista_pasajeros_por_parada_apunta_y_quita', async () => {
    await render('r1');
    const list = () =>
      Array.from(page.querySelectorAll('.passenger')).map((p) =>
        p.textContent?.replace(/\s+/g, ' ').trim(),
      );
    expect(list()[0]).toContain('Lucía');
    expect(list()[0]).toContain('Plaza');

    await type(page.querySelector<HTMLInputElement>('#passenger-name')!, 'Sara');
    await type(page.querySelector<HTMLSelectElement>('#passenger-stop')!, 's2');
    button('Apuntar')!.click();
    await settle();
    expect(api.addPassenger).toHaveBeenCalledWith('r1', { fullName: 'Sara', stopId: 's2' });
    expect(list().some((p) => p?.includes('Sara'))).toBe(true);
    expect(
      Array.from(page.querySelectorAll('.passenger .name')).map((n) => n.textContent?.trim()),
    ).toEqual(['Lucía', 'Sara', 'Mario']);

    const lucia = Array.from(page.querySelectorAll<HTMLElement>('.passenger')).find((p) =>
      p.textContent?.includes('Lucía'),
    )!;
    button('Quitar', lucia)!.click();
    await settle();
    expect(api.removePassenger).toHaveBeenCalledWith('r1', 'p1');
    expect(list().some((p) => p?.includes('Lucía'))).toBe(false);
  });

  it('CA5_una_ruta_nueva_no_muestra_asignacion_ni_pasajeros_hasta_guardarla', async () => {
    await render(null);

    expect(page.querySelector('#vehicle')).toBeNull();
    expect(page.querySelector('#passenger-name')).toBeNull();
    expect(api.passengers).not.toHaveBeenCalled();
  });

  it('CA6_dar_de_baja_pide_confirmacion_y_vuelve_al_listado', async () => {
    await render('r1');

    button('Dar de baja')!.click();
    await settle();
    expect(api.remove).not.toHaveBeenCalled();
    button('Sí, dar de baja')!.click();
    await settle();

    expect(api.remove).toHaveBeenCalledWith('r1');
    expect(navigate).toHaveBeenCalledWith(['/rutas']);
  });

  it('CA6_un_409_por_viaje_en_curso_muestra_el_mensaje_y_la_ruta_sigue', async () => {
    api.remove.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { detail: 'No se puede dar de baja una ruta mientras tiene un viaje en curso.' },
          }),
      ),
    );
    await render('r1');

    button('Dar de baja')!.click();
    await settle();
    button('Sí, dar de baja')!.click();
    await settle();

    expect(alert()).toContain('viaje en curso');
    expect(navigate).not.toHaveBeenCalled();
    expect(nameInput().value).toBe('Colegio – mañana');
  });

  it('CA3_si_falla_la_carga_no_muestra_el_editor_y_ofrece_reintentar', async () => {
    api.get.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 500 })));
    await render('r1');

    expect(page.querySelector('#route-name')).toBeNull();
    expect(button('Guardar')).toBeUndefined();
    expect(button('Asignar')).toBeUndefined();
    button('Reintentar')!.click();
    await settle();
    expect(nameInput().value).toBe('Colegio – mañana');
  });

  it('CA3_mientras_carga_la_ruta_no_se_puede_asignar_ni_anadir_paradas', async () => {
    const pending = new Subject<RouteDetail>();
    api.get.mockReturnValueOnce(pending);
    await render('r1');

    expect(button('Asignar')?.disabled ?? true).toBe(true);
    clickMap(40.5, -3.6);
    pending.next(route);
    pending.complete();
    await settle();

    expect(stops()).toHaveLength(3);
    expect(button('Asignar')!.disabled).toBe(false);
  });

  it('CA4_si_no_se_cargan_los_vehiculos_el_selector_conserva_el_asignado', async () => {
    api.get.mockReturnValue(of({ ...route, vehicleId: 'v1', driverId: 'u2' }));
    api.vehicles.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    await render('r1');

    expect(page.querySelector<HTMLSelectElement>('#vehicle')!.value).toBe('v1');
    button('Asignar')!.click();
    await settle();
    expect(api.assign).toHaveBeenCalledWith('r1', { vehicleId: 'v1', driverId: 'u2', version: 7 });
  });

  it('CA2_los_nombres_provisionales_no_se_repiten_al_quitar_paradas', async () => {
    await render(null);
    clickMap(40.1, -3.1);
    clickMap(40.2, -3.2);
    clickMap(40.3, -3.3);
    await settle();
    button('Quitar', stop(0))!.click();
    await settle();
    clickMap(40.4, -3.4);
    await settle();

    const names = stops().map((s) => s.querySelector<HTMLInputElement>('.stop-name')!.value);
    expect(new Set(names).size).toBe(names.length);
  });

  it('CA3_mientras_se_guarda_no_se_anaden_paradas_que_luego_se_perderian', async () => {
    const saving = new Subject<RouteDetail>();
    api.update.mockReturnValueOnce(saving);
    await render('r1');

    button('Guardar')!.click();
    clickMap(40.5, -3.6);
    await settle();
    expect(stops()).toHaveLength(3);
    saving.next({ ...route, version: 8 });
    saving.complete();
    await settle();

    expect(stops()).toHaveLength(3);
  });

  it('CA2_al_reabrir_una_ruta_los_nombres_provisionales_no_repiten_los_existentes', async () => {
    api.get.mockReturnValue(
      of({
        ...route,
        stops: [
          { ...route.stops[0], name: 'Parada 1' },
          { ...route.stops[1], order: 2, name: 'Parada 3' },
        ],
      }),
    );
    await render('r1');

    clickMap(40.5, -3.6);
    await settle();

    const names = stops().map((s) => s.querySelector<HTMLInputElement>('.stop-name')!.value);
    expect(new Set(names).size).toBe(names.length);
  });

  it('CA3_guardar_las_paradas_no_borra_el_vehiculo_elegido_sin_asignar', async () => {
    await render('r1');
    await type(page.querySelector<HTMLSelectElement>('#vehicle')!, 'v1');

    button('Guardar')!.click();
    await settle();

    expect(page.querySelector<HTMLSelectElement>('#vehicle')!.value).toBe('v1');
  });

  it('CA3_mientras_se_guarda_las_paradas_y_el_nombre_no_se_pueden_editar', async () => {
    api.update.mockReturnValueOnce(new Subject<RouteDetail>());
    await render('r1');

    button('Guardar')!.click();
    await settle();

    expect(nameInput().disabled).toBe(true);
    expect(stop(0).querySelector<HTMLInputElement>('.stop-name')!.disabled).toBe(true);
    expect(button('Quitar', stop(2))!.disabled).toBe(true);
  });

  it('CA5_una_lista_de_pasajeros_antigua_no_borra_al_recien_apuntado', async () => {
    const stale = new Subject<Passenger[]>();
    api.passengers.mockReturnValueOnce(of(passengers)).mockReturnValueOnce(stale);
    await render('r1');
    button('Guardar')!.click(); // recarga los pasajeros (queda pendiente)
    await settle();

    await type(page.querySelector<HTMLInputElement>('#passenger-name')!, 'Sara');
    await type(page.querySelector<HTMLSelectElement>('#passenger-stop')!, 's2');
    button('Apuntar')!.click();
    await settle();
    stale.next(passengers);
    stale.complete();
    await settle();

    expect(
      Array.from(page.querySelectorAll('.passenger .name')).map((n) => n.textContent?.trim()),
    ).toContain('Sara');
  });

  it('CA2_renombrar_a_mano_a_Parada_N_no_hace_repetir_el_siguiente', async () => {
    await render(null);
    clickMap(40.1, -3.1);
    await settle();
    await type(stop(0).querySelector<HTMLInputElement>('.stop-name')!, 'Parada 2');
    clickMap(40.2, -3.2);
    await settle();

    const names = stops().map((s) => s.querySelector<HTMLInputElement>('.stop-name')!.value);
    expect(new Set(names).size).toBe(names.length);
  });

  it('CA3_guardar_conserva_los_segundos_de_una_hora_que_no_se_toco', async () => {
    api.get.mockReturnValue(
      of({
        ...route,
        stops: route.stops.map((s, i) => (i === 0 ? { ...s, scheduledTime: '07:45:30' } : s)),
      }),
    );
    await render('r1');

    button('Guardar')!.click();
    await settle();

    expect(api.update.mock.calls[0][1].stops[0].scheduledTime).toBe('07:45:30');
  });

  it('CA5_apuntar_mientras_se_recargan_los_pasajeros_no_deja_nombres_de_parada_antiguos', async () => {
    const fresh = new Subject<Passenger[]>();
    api.passengers.mockReturnValueOnce(of(passengers)).mockReturnValueOnce(fresh);
    await render('r1');
    button('Guardar')!.click();
    await settle();

    await type(page.querySelector<HTMLInputElement>('#passenger-name')!, 'Sara');
    await type(page.querySelector<HTMLSelectElement>('#passenger-stop')!, 's2');
    button('Apuntar')!.click();
    await settle();
    fresh.next(passengers.map((p) => (p.id === 'p1' ? { ...p, stopName: 'Plaza Mayor' } : p)));
    fresh.complete();
    await settle();

    const text = Array.from(page.querySelectorAll('.passenger')).map((p) => p.textContent ?? '');
    expect(text.find((t) => t.includes('Lucía'))).toContain('Plaza Mayor');
    expect(text.some((t) => t.includes('Sara'))).toBe(true);
  });

  it('CA5_apuntar_y_quitar_durante_la_recarga_no_resucita_al_pasajero', async () => {
    const fresh = new Subject<Passenger[]>();
    api.passengers.mockReturnValueOnce(of(passengers)).mockReturnValueOnce(fresh);
    await render('r1');
    button('Guardar')!.click();
    await settle();

    await type(page.querySelector<HTMLInputElement>('#passenger-name')!, 'Sara');
    await type(page.querySelector<HTMLSelectElement>('#passenger-stop')!, 's2');
    button('Apuntar')!.click();
    await settle();
    const sara = Array.from(page.querySelectorAll<HTMLElement>('.passenger')).find((p) =>
      p.textContent?.includes('Sara'),
    )!;
    button('Quitar', sara)!.click();
    await settle();
    fresh.next(passengers);
    fresh.complete();
    await settle();

    expect(
      Array.from(page.querySelectorAll('.passenger .name')).map((n) => n.textContent?.trim()),
    ).not.toContain('Sara');
  });

  it('CA5_si_fallan_los_pasajeros_no_dice_que_no_hay_y_ofrece_reintentar', async () => {
    api.passengers.mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 500 })));
    await render('r1');

    const panel = page.querySelector<HTMLElement>('.passengers-card')!;
    expect(panel.textContent).not.toContain('Todavía no hay pasajeros');
    expect(panel.textContent).toContain('No se han podido cargar los pasajeros');
    button('Reintentar', panel)!.click();
    await settle();
    expect(
      Array.from(page.querySelectorAll('.passenger .name')).map((n) => n.textContent?.trim()),
    ).toEqual(['Lucía', 'Mario']);
  });

  it('CA5_apuntar_un_pasajero_no_bloquea_las_paradas', async () => {
    api.addPassenger.mockReturnValueOnce(new Subject<Passenger>());
    await render('r1');
    await type(page.querySelector<HTMLInputElement>('#passenger-name')!, 'Sara');
    await type(page.querySelector<HTMLSelectElement>('#passenger-stop')!, 's2');

    button('Apuntar')!.click();
    await settle();

    expect(stop(0).querySelector<HTMLInputElement>('.stop-name')!.disabled).toBe(false);
  });

  it('CA12_spec021_el boton Enlace para la familia genera el enlace y copia la URL completa', async () => {
    const writeText = vi.fn(() => Promise.resolve());
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });
    await render('r1');

    const row = Array.from(page.querySelectorAll('.passenger')).find((li) =>
      li.textContent?.includes('Lucía'),
    )!;
    button('Enlace para la familia', row)!.click();
    await settle();

    expect(api['trackingLink']).toHaveBeenCalledWith('r1', 'p1');
    expect(writeText).toHaveBeenCalledWith(`${location.origin}/seguimiento/abc`);
  });
});
