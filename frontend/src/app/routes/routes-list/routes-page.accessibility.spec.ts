import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { RouteSummary } from './route-admin.models';
import { RouteAdminService } from './route-admin.service';
import { RoutesPage } from './routes-page';

/** Spec 026, CA-7: la ruta sin plaza adaptada sale con un chip ámbar en Rutas. */
describe('RoutesPage: aviso de plaza adaptada (spec 026)', () => {
  const routes: RouteSummary[] = [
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
      vehicleId: 'v1',
      driverId: null,
      accessibilityWarning: false,
    },
  ];

  it('CA7_la ruta con accessibilityWarning muestra el chip ámbar "Sin plaza adaptada"', async () => {
    TestBed.configureTestingModule({
      imports: [RoutesPage],
      providers: [
        provideRouter([]),
        {
          provide: RouteAdminService,
          useValue: {
            list: vi.fn(() => of(routes)),
            vehicles: vi.fn(() => of([{ id: 'v1', plate: '1234ABC' }])),
            drivers: vi.fn(() => of([])),
          },
        },
      ],
    });
    const fixture = TestBed.createComponent(RoutesPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    const page = fixture.nativeElement as HTMLElement;
    const row = (name: string) =>
      Array.from(page.querySelectorAll('.route-row')).find((r) => r.textContent?.includes(name))!;

    const chip = row('Educación especial').querySelector('.badge[data-tone="warning"]');
    expect(chip?.textContent?.trim()).toBe('Sin plaza adaptada');
    expect(chip?.querySelector('app-icon')).not.toBeNull();
    expect(row('Trabajadores').textContent).not.toContain('Sin plaza adaptada');
  });
});
