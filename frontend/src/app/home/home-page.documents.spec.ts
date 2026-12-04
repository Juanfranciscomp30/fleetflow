import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { InvoicesService } from '../billing/invoices/invoices.service';
import { stats } from '../design/page.test-helpers';
import { ComplianceDocumentsService } from '../fleet/documents/compliance-documents.service';
import { VehiclesService } from '../fleet/vehicles/vehicles.service';
import { IncidentsService } from '../incidents/incidents.service';
import { HomePage } from './home-page';
import { HomeService } from './home.service';

/** Spec 022, CA-8: el panel de inicio suma el indicador "Documentos por renovar" (Expired + Expiring). */
describe('HomePage: documentos por renovar (spec 022)', () => {
  const doc = (id: string, status: string) => ({
    id,
    type: 'Itv',
    vehicleId: 'v1',
    vehiclePlate: '1111AAA',
    driverUserId: null,
    reference: null,
    expiresOn: '2027-01-01',
    status,
    daysLeft: 10,
  });

  async function render(documents: () => Observable<unknown>): Promise<HTMLElement> {
    await TestBed.configureTestingModule({
      imports: [HomePage],
      providers: [
        provideRouter([]),
        { provide: VehiclesService, useValue: { list: vi.fn(() => of([])) } },
        {
          provide: HomeService,
          // Spec 026: el panel también pide las rutas (para las que no tienen plaza adaptada).
          useValue: { activeTrips: vi.fn(() => of([])), routes: vi.fn(() => of([])) },
        },
        { provide: IncidentsService, useValue: { list: vi.fn(() => of([])) } },
        { provide: InvoicesService, useValue: { list: vi.fn(() => of([])) } },
        { provide: ComplianceDocumentsService, useValue: { list: vi.fn(documents) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(HomePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const indicator = (page: HTMLElement) =>
    stats(page).find(([label]) => label === 'Documentos por renovar');

  it('CA8_cuenta los documentos caducados y por caducar', async () => {
    const page = await render(() =>
      of([doc('a', 'Expired'), doc('b', 'Expiring'), doc('c', 'Ok'), doc('d', 'Expiring')]),
    );

    expect(indicator(page)).toEqual(['Documentos por renovar', '3']);
    const card = Array.from(page.querySelectorAll('.stat')).find((s) =>
      s.textContent?.includes('Documentos por renovar'),
    );
    expect(card?.tagName).toBe('A');
    expect(card?.getAttribute('href')).toBe('/flota');
    expect(card?.getAttribute('data-tone')).toBe('warning');
  });

  it('CA8_si los documentos no cargan el indicador muestra "—"', async () => {
    const page = await render(() => throwError(() => new HttpErrorResponse({ status: 500 })));

    expect(indicator(page)).toEqual(['Documentos por renovar', '—']);
  });
});
