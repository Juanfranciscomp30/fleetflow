import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { InvoicesService } from '../billing/invoices/invoices.service';
import { VehiclesService } from '../fleet/vehicles/vehicles.service';
import { IncidentsService } from '../incidents/incidents.service';
import { HomePage } from './home-page';
import { HomeService } from './home.service';

/** Spec 026, CA-7: las rutas sin plaza adaptada salen en el panel de inicio con el chip ámbar. */
describe('HomePage: rutas sin plaza adaptada (spec 026)', () => {
  async function render(routes: unknown[]): Promise<HTMLElement> {
    await TestBed.configureTestingModule({
      imports: [HomePage],
      providers: [
        provideRouter([]),
        { provide: VehiclesService, useValue: { list: vi.fn(() => of([])) } },
        {
          provide: HomeService,
          useValue: { activeTrips: vi.fn(() => of([])), routes: vi.fn(() => of(routes)) },
        },
        { provide: IncidentsService, useValue: { list: vi.fn(() => of([])) } },
        { provide: InvoicesService, useValue: { list: vi.fn(() => of([])) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(HomePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('CA7_lista las rutas con accessibilityWarning con el chip "Sin plaza adaptada"', async () => {
    const page = await render([
      {
        id: 'r1',
        name: 'Educación especial',
        stopCount: 3,
        vehicleId: 'v1',
        driverId: null,
        accessibilityWarning: true,
      },
      {
        id: 'r2',
        name: 'Trabajadores',
        stopCount: 2,
        vehicleId: 'v2',
        driverId: null,
        accessibilityWarning: false,
      },
    ]);

    const items = Array.from(page.querySelectorAll('.accessibility-card li'));
    expect(items.length).toBe(1);
    expect(items[0].textContent).toContain('Educación especial');
    expect(items[0].querySelector('.badge[data-tone="warning"]')?.textContent?.trim()).toBe(
      'Sin plaza adaptada',
    );
    expect(items[0].querySelector('a')?.getAttribute('href')).toBe('/rutas/r1');
  });

  it('CA7_sin rutas avisadas no muestra el bloque', async () => {
    const page = await render([
      {
        id: 'r2',
        name: 'Trabajadores',
        stopCount: 2,
        vehicleId: 'v2',
        driverId: null,
        accessibilityWarning: false,
      },
    ]);

    expect(page.querySelector('.accessibility-card')).toBeNull();
  });
});
