import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { RouteDetail } from '../live-map/tracking.models';
import { DriverPage } from './driver-page';
import { DriverTripsService } from './driver-trips.service';

/** Spec 028, CA-5: el conductor ve por qué no puede salir con un autocar con documentos caducados. */
describe('DriverPage · documentación caducada (spec 028)', () => {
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
  const detail =
    'El autocar 1234KLM no puede salir: tiene la documentación caducada (ITV del 03/12/2026). Renueva el documento en Flota.';

  let api: Record<keyof DriverTripsService, ReturnType<typeof vi.fn>>;
  let fixture: ComponentFixture<DriverPage>;
  let page: HTMLElement;

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const button = (text: string) =>
    Array.from(page.querySelectorAll('button')).find((b) => b.textContent?.trim() === text) as
      HTMLButtonElement | undefined;

  beforeEach(async () => {
    api = {
      myRoutes: vi.fn(() => of([route])),
      currentTrip: vi.fn(() => of(null)),
      start: vi.fn(() =>
        throwError(
          () =>
            new HttpErrorResponse({
              status: 409,
              error: { title: 'Documentación caducada', detail },
            }),
        ),
      ),
      record: vi.fn(),
      finish: vi.fn(),
    };
    TestBed.configureTestingModule({
      imports: [DriverPage],
      providers: [{ provide: DriverTripsService, useValue: api }],
    });
    await TestBed.compileComponents();
    fixture = TestBed.createComponent(DriverPage);
    page = fixture.nativeElement as HTMLElement;
    await settle();
  });

  it('CA5_el 409 de documentación caducada se muestra con su detalle y no se borra al refrescar', async () => {
    button('Iniciar viaje')!.click();
    await settle();
    button('Confirmar y salir')!.click();
    await settle();

    expect(api.start).toHaveBeenCalled();
    expect(page.querySelector('[role="alert"]')?.textContent?.trim()).toBe(detail);
    // No se vuelve a pedir el viaje en curso (eso borraba el aviso) y no se puede reintentar sin más.
    expect(api.currentTrip).toHaveBeenCalledTimes(1);
  });
});
