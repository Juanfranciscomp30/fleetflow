import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { Passenger, RouteDetail } from './route-admin.models';
import { RouteAdminService } from './route-admin.service';
import { RouteEditorPage } from './route-editor-page';
import { StopsMap } from './stops-map';

/** Spec 026, CA-2 y CA-7 en la ficha de la ruta: pasajeros que necesitan plaza de silla de ruedas. */
describe('RouteEditorPage: pasajeros en silla de ruedas (spec 026)', () => {
  const route: RouteDetail = {
    id: 'r1',
    name: 'Educación especial',
    vehicleId: 'v1',
    driverId: null,
    version: 3,
    stops: [
      { id: 's1', order: 1, name: 'Plaza', latitude: 40.41, longitude: -3.7, scheduledTime: null },
    ],
    accessibilityWarning: true,
  };
  const passengers: Passenger[] = [
    {
      id: 'p1',
      routeId: 'r1',
      fullName: 'Lucía',
      stopId: 's1',
      stopOrder: 1,
      stopName: 'Plaza',
      needsWheelchairSpace: true,
    },
    {
      id: 'p2',
      routeId: 'r1',
      fullName: 'Mario',
      stopId: 's1',
      stopOrder: 1,
      stopName: 'Plaza',
      needsWheelchairSpace: false,
    },
  ];
  let api: Partial<Record<keyof RouteAdminService, ReturnType<typeof vi.fn>>>;
  let page: HTMLElement;
  let settle: () => Promise<void>;

  beforeEach(async () => {
    api = {
      get: vi.fn(() => of(route)),
      passengers: vi.fn(() => of(passengers)),
      addPassenger: vi.fn((_id, body) =>
        of({ id: 'p3', routeId: 'r1', stopOrder: 1, stopName: 'Plaza', ...body }),
      ),
      vehicles: vi.fn(() => of([{ id: 'v1', plate: '1234ABC' }])),
      expiredVehicleDocuments: vi.fn(() => of([])),
      drivers: vi.fn(() => of([])),
    };
    TestBed.configureTestingModule({
      imports: [RouteEditorPage],
      providers: [
        provideRouter([]),
        { provide: RouteAdminService, useValue: api },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ id: 'r1' }) } },
        },
      ],
    });
    TestBed.overrideComponent(RouteEditorPage, {
      set: {
        providers: [
          { provide: StopsMap, useValue: { init: vi.fn(), setStops: vi.fn(), destroy: vi.fn() } },
        ],
      },
    });
    const fixture = TestBed.createComponent(RouteEditorPage);
    page = fixture.nativeElement as HTMLElement;
    settle = async () => {
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    };
    await settle();
  });

  const passenger = (name: string) =>
    Array.from(page.querySelectorAll('.passenger')).find((p) => p.textContent?.includes(name))!;

  it('CA7_el pasajero que necesita plaza muestra el icono de accesibilidad', () => {
    const icon = passenger('Lucía').querySelector('.wheelchair');
    expect(icon?.querySelector('app-icon')).not.toBeNull();
    expect(icon?.getAttribute('title')).toBe('Necesita plaza de silla de ruedas');
    expect(passenger('Mario').querySelector('.wheelchair')).toBeNull();
  });

  it('CA2_apuntar a un pasajero marcando silla de ruedas lo envía a la API', async () => {
    const name = page.querySelector<HTMLInputElement>('#passenger-name')!;
    name.value = 'Pablo';
    name.dispatchEvent(new Event('input'));
    const stop = page.querySelector<HTMLSelectElement>('#passenger-stop')!;
    stop.value = 's1';
    stop.dispatchEvent(new Event('change'));
    page.querySelector<HTMLInputElement>('#passenger-wheelchair')!.click();
    await settle();

    Array.from(page.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Apuntar')!
      .click();
    await settle();

    expect(api.addPassenger).toHaveBeenCalledWith('r1', {
      fullName: 'Pablo',
      stopId: 's1',
      needsWheelchairSpace: true,
    });
    expect(passenger('Pablo').querySelector('.wheelchair')).not.toBeNull();
  });

  it('CA7_la ficha de la ruta avisa de que no hay plaza adaptada', () => {
    const chip = page.querySelector('.badge[data-tone="warning"].accessibility-warning');
    expect(chip?.textContent?.trim()).toBe('Sin plaza adaptada');
  });
});
