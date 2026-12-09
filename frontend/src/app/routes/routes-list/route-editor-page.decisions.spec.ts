import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ToastService } from '../../design/toast.service';
import { Passenger, RouteDetail } from './route-admin.models';
import { RouteAdminService } from './route-admin.service';
import { RouteEditorPage } from './route-editor-page';
import { StopsMap } from './stops-map';

/**
 * Spec 028: la oficina ve claramente qué autocar no se puede asignar y por qué (CA-5 documentación caducada,
 * CA-10 plaza adaptada) y hasta cuándo vale el enlace de la familia (CA-9).
 */
describe('RouteEditorPage · decisiones de la spec 028', () => {
  const route: RouteDetail = {
    id: 'r1',
    name: 'Educación especial',
    vehicleId: 'v1',
    driverId: null,
    version: 3,
    stops: [
      { id: 's1', order: 1, name: 'Plaza', latitude: 40.41, longitude: -3.7, scheduledTime: null },
    ],
    accessibilityWarning: false,
  };
  const wheelchair = (id: string, fullName: string): Passenger => ({
    id,
    routeId: 'r1',
    fullName,
    stopId: 's1',
    stopOrder: 1,
    stopName: 'Plaza',
    needsWheelchairSpace: true,
  });

  let api: Partial<Record<keyof RouteAdminService, ReturnType<typeof vi.fn>>>;
  let toast: { success: ReturnType<typeof vi.fn>; error: ReturnType<typeof vi.fn> };
  let page: HTMLElement;
  let settle: () => Promise<void>;

  async function render(): Promise<void> {
    TestBed.configureTestingModule({
      imports: [RouteEditorPage],
      providers: [
        provideRouter([]),
        { provide: RouteAdminService, useValue: api },
        { provide: ToastService, useValue: toast },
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
  }

  const vehicleSelect = () => page.querySelector<HTMLSelectElement>('#vehicle')!;
  const optionText = (id: string) =>
    Array.from(vehicleSelect().options)
      .find((o) => o.value === id)
      ?.textContent?.trim();
  const choose = async (id: string) => {
    vehicleSelect().value = id;
    vehicleSelect().dispatchEvent(new Event('change'));
    await settle();
  };
  const assignButton = () =>
    Array.from(page.querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === 'Asignar',
    ) as HTMLButtonElement;
  const blocked = () => page.querySelector('.assign-blocked[role="alert"]')?.textContent?.trim();

  beforeEach(() => {
    toast = { success: vi.fn(), error: vi.fn() };
    api = {
      get: vi.fn(() => of(route)),
      passengers: vi.fn(() => of([wheelchair('p1', 'Lucía'), wheelchair('p2', 'Hugo')])),
      assign: vi.fn((_id, body) => of({ ...route, ...body, version: 4 })),
      trackingLink: vi.fn(() => of({ url: '/seguimiento/abc', expiresOn: '2027-06-30' })),
      vehicles: vi.fn(() =>
        of([
          { id: 'v1', plate: '1234KLM', wheelchairSpaces: 2 },
          { id: 'v2', plate: '5678LMN', wheelchairSpaces: 0 },
          { id: 'v3', plate: '9012MNP', wheelchairSpaces: 3 },
          { id: 'v4', plate: '3456NPR', wheelchairSpaces: 1 },
        ]),
      ),
      expiredVehicleDocuments: vi.fn(() =>
        of([{ vehicleId: 'v3', type: 'Itv', expiresOn: '2026-12-03' }]),
      ),
      drivers: vi.fn(() => of([])),
    };
  });

  it('CA10_los autocares sin plazas adaptadas suficientes salen marcados y elegir uno explica por qué no se puede asignar', async () => {
    await render();

    expect(optionText('v1')).toBe('1234KLM');
    expect(optionText('v2')).toBe('5678LMN · sin plaza adaptada');
    expect(optionText('v4')).toBe('3456NPR · sin plaza adaptada');

    await choose('v2');

    expect(blocked()).toBe(
      'No se puede asignar 5678LMN: tiene 0 plazas adaptadas y la ruta necesita 2.',
    );
    expect(assignButton().disabled).toBe(true);

    await choose('v4');
    expect(blocked()).toBe(
      'No se puede asignar 3456NPR: tiene 1 plaza adaptada y la ruta necesita 2.',
    );

    await choose('v1');
    expect(blocked()).toBeUndefined();
    expect(assignButton().disabled).toBe(false);
  });

  it('CA5_el autocar con documentación caducada sale marcado y no se puede asignar', async () => {
    await render();

    expect(optionText('v3')).toBe('9012MNP · documentación caducada');

    await choose('v3');

    expect(blocked()).toBe(
      'No se puede asignar 9012MNP: tiene la documentación caducada (ITV del 03/12/2026). Renuévala en Flota.',
    );
    expect(assignButton().disabled).toBe(true);
    expect(api.assign).not.toHaveBeenCalled();
  });

  it('CA10_si la API responde 409 sin plaza adaptada el motivo sale junto al botón Asignar', async () => {
    api.assign!.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: {
              title: 'Sin plaza adaptada',
              detail: 'El vehículo tiene 0 plazas adaptadas y la ruta necesita 2',
            },
          }),
      ),
    );
    // La lista de autocares está desfasada: dice que v4 tiene plazas de sobra.
    api.vehicles!.mockReturnValue(of([{ id: 'v4', plate: '3456NPR', wheelchairSpaces: 5 }]));
    await render();

    await choose('v4');
    assignButton().click();
    await settle();

    expect(blocked()).toBe(
      'No se puede asignar 3456NPR: El vehículo tiene 0 plazas adaptadas y la ruta necesita 2',
    );
  });

  it('CA9_al copiar el enlace de la familia se dice hasta qué día vale', async () => {
    Object.defineProperty(navigator, 'clipboard', {
      value: { writeText: vi.fn(() => Promise.resolve()) },
      configurable: true,
    });
    await render();

    const row = Array.from(page.querySelectorAll('.passenger')).find((li) =>
      li.textContent?.includes('Lucía'),
    )!;
    Array.from(row.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Enlace para la familia')!
      .click();
    await settle();
    await Promise.resolve();

    expect(toast.success).toHaveBeenCalledWith(
      'Enlace de Lucía copiado (válido hasta el 30/06/2027, fin de curso)',
    );
  });
});
