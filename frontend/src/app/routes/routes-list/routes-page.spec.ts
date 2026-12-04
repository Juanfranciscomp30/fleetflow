import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { RouteSummary } from './route-admin.models';
import { RouteAdminService } from './route-admin.service';
import { RoutesPage } from './routes-page';

describe('RoutesPage (spec 016, CA-1)', () => {
  const routes: RouteSummary[] = [
    { id: 'r1', name: 'Colegio – mañana', stopCount: 3, vehicleId: 'v1', driverId: 'u2' },
    { id: 'r2', name: 'Trabajadores', stopCount: 2, vehicleId: null, driverId: null },
  ];

  let api: Partial<Record<keyof RouteAdminService, ReturnType<typeof vi.fn>>>;
  let fixture: ComponentFixture<RoutesPage>;
  let page: HTMLElement;

  async function render(): Promise<void> {
    TestBed.configureTestingModule({
      imports: [RoutesPage],
      providers: [provideRouter([]), { provide: RouteAdminService, useValue: api }],
    });
    fixture = TestBed.createComponent(RoutesPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const row = (name: string) =>
    Array.from(page.querySelectorAll('.route-row')).find((r) => r.textContent?.includes(name));
  const button = (text: string) =>
    Array.from(page.querySelectorAll('a, button')).find((b) => b.textContent?.trim() === text) as
      HTMLElement | undefined;

  beforeEach(() => {
    api = {
      list: vi.fn(() => of(routes)),
      vehicles: vi.fn(() => of([{ id: 'v1', plate: '1234ABC' }])),
      drivers: vi.fn(() =>
        of([{ id: 'u2', email: 'c@x.es', fullName: 'Carlos Ruiz', role: 'Driver' }]),
      ),
    };
  });

  it('CA1_muestra_cada_ruta_con_paradas_matricula_y_conductor', async () => {
    await render();

    expect(row('Colegio – mañana')?.textContent).toContain('3 paradas');
    expect(row('Colegio – mañana')?.textContent).toContain('1234ABC');
    expect(row('Colegio – mañana')?.textContent).toContain('Carlos Ruiz');
    expect(row('Trabajadores')?.textContent).toContain('Sin asignar');
    expect(row('Trabajadores')?.querySelector('a')?.getAttribute('href')).toBe('/rutas/r2');
  });

  it('CA1_sin_rutas_muestra_un_estado_vacio_con_nueva_ruta', async () => {
    api.list = vi.fn(() => of([]));
    await render();

    expect(page.querySelector('.empty-state')?.textContent).toContain('Aún no hay rutas');
    expect(button('Nueva ruta')?.getAttribute('href')).toBe('/rutas/nueva');
  });

  it('CA1_si_falla_la_carga_muestra_el_error_y_reintentar', async () => {
    api.list = vi
      .fn()
      .mockReturnValueOnce(throwError(() => new HttpErrorResponse({ status: 0 })))
      .mockReturnValue(of(routes));
    await render();

    expect(page.querySelector('[role="alert"]')).toBeTruthy();
    expect(page.querySelector('.empty-state')?.textContent ?? '').not.toContain('Aún no hay rutas');
    button('Reintentar')!.click();
    fixture.detectChanges();

    expect(page.querySelector('[role="alert"]')).toBeNull();
    expect(row('Trabajadores')).toBeTruthy();
  });

  it('CA1_si_fallan_vehiculos_o_conductores_el_listado_se_muestra_igual', async () => {
    api.vehicles = vi.fn(() => throwError(() => new HttpErrorResponse({ status: 500 })));
    await render();

    expect(row('Colegio – mañana')?.textContent).toContain('3 paradas');
  });

  it('CA1_reintentar_vuelve_a_pedir_vehiculos_y_conductores', async () => {
    const down = () => throwError(() => new HttpErrorResponse({ status: 0 }));
    api.list = vi.fn().mockReturnValueOnce(down()).mockReturnValue(of(routes));
    api.vehicles = vi
      .fn()
      .mockReturnValueOnce(down())
      .mockReturnValue(of([{ id: 'v1', plate: '1234ABC' }]));
    api.drivers = vi
      .fn()
      .mockReturnValueOnce(down())
      .mockReturnValue(
        of([{ id: 'u2', email: 'c@x.es', fullName: 'Carlos Ruiz', role: 'Driver' }]),
      );
    await render();

    button('Reintentar')!.click();
    fixture.detectChanges();

    expect(row('Colegio – mañana')?.textContent).toContain('1234ABC');
    expect(row('Colegio – mañana')?.textContent).toContain('Carlos Ruiz');
  });
});
