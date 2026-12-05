import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Observable, of, throwError } from 'rxjs';
import { InvoicesService } from '../billing/invoices/invoices.service';
import { stats } from '../design/page.test-helpers';
import { ComplianceDocumentsService } from '../fleet/documents/compliance-documents.service';
import { VehiclesService } from '../fleet/vehicles/vehicles.service';
import { IncidentSummary } from '../incidents/incident';
import { IncidentsService } from '../incidents/incidents.service';
import { ActiveTrip } from './active-trip';
import { HomePage } from './home-page';
import { HomeService } from './home.service';

/** Spec 017, CA-2 a CA-5: panel de inicio. */
describe('HomePage (spec 017)', () => {
  const incident = (id: string, status: IncidentSummary['status'], reportedAt: string): IncidentSummary => ({
    id,
    type: 'Delay',
    title: `Incidencia ${id}`,
    status,
    vehicleId: null,
    routeId: null,
    reportedBy: 'u1',
    reportedAt,
  });

  const trips: ActiveTrip[] = [
    { id: 't1', routeId: 'r1', routeName: 'Escolar Colegio Sol', vehicleId: 'v1', driverId: 'd1', startedAt: '2026-12-15T07:40:00Z', passengersOnBoard: 3 },
    { id: 't2', routeId: 'r2', routeName: 'Polígono Fuente del Jarro', vehicleId: 'v2', driverId: 'd2', startedAt: '2026-12-15T06:10:00Z', passengersOnBoard: 12 },
  ];

  let sources: {
    vehicles: () => Observable<unknown>;
    trips: () => Observable<unknown>;
    incidents: () => Observable<unknown>;
    invoices: () => Observable<unknown>;
  };
  let invoicesList: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 15, 9, 0)); // 15/12/2026 09:00: el mes anterior es noviembre
    sources = {
      vehicles: () =>
        of([
          { id: 'v1', plate: '1111AAA', brand: 'Mercedes', model: 'Tourismo', seats: 55 },
          { id: 'v2', plate: '2222BBB', brand: 'Volvo', model: '9700', seats: 60 },
        ]),
      trips: () => of(trips),
      incidents: () =>
        of([
          incident('a', 'Open', '2026-12-14T10:00:00Z'),
          incident('b', 'InProgress', '2026-12-15T08:00:00Z'),
          incident('c', 'Resolved', '2026-12-15T08:30:00Z'),
          incident('d', 'Open', '2026-12-10T10:00:00Z'),
          incident('e', 'Open', '2026-12-12T10:00:00Z'),
          incident('f', 'Open', '2026-12-13T10:00:00Z'),
          incident('g', 'Open', '2026-12-01T10:00:00Z'),
        ]),
      invoices: () =>
        of([
          { id: 'i1', number: '2026-0020', year: 2026, month: 11, customerId: 'c1', customerName: 'Colegio Sol', total: 1430, issuedAt: '2026-12-01T05:00:00Z' },
          { id: 'i2', number: '2026-0021', year: 2026, month: 11, customerId: 'c2', customerName: 'Empresa Luna', total: 2200.5, issuedAt: '2026-12-01T05:00:00Z' },
        ]),
    };
  });

  afterEach(() => vi.useRealTimers());

  async function render(): Promise<HTMLElement> {
    invoicesList = vi.fn(() => sources.invoices());
    await TestBed.configureTestingModule({
      imports: [HomePage],
      providers: [
        provideRouter([]),
        { provide: VehiclesService, useValue: { list: vi.fn(() => sources.vehicles()) } },
        {
          provide: HomeService,
          // Spec 026: el panel también pide las rutas (para las que no tienen plaza adaptada).
          useValue: { activeTrips: vi.fn(() => sources.trips()), routes: vi.fn(() => of([])) },
        },
        { provide: IncidentsService, useValue: { list: vi.fn(() => sources.incidents()) } },
        { provide: InvoicesService, useValue: { list: invoicesList } },
        // Spec 022: quinto indicador, "Documentos por renovar".
        { provide: ComplianceDocumentsService, useValue: { list: vi.fn(() => of([])) } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(HomePage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const failing = () => throwError(() => new HttpErrorResponse({ status: 500 }));
  const text = (el: Element | null) => el?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  it('CA2_muestra vehículos, viajes en curso, incidencias abiertas y lo facturado el mes anterior', async () => {
    const page = await render();

    expect(stats(page)).toEqual([
      ['Vehículos', '2'],
      ['Viajes en curso', '2'],
      ['Incidencias abiertas', '5'],
      ['Facturado en noviembre 2026', '3.630,50 €'],
      ['Documentos por renovar', '0'],
    ]);
    expect(invoicesList).toHaveBeenCalledWith({ year: 2026, month: 11 });
    const subs = Array.from(page.querySelectorAll('.stat .stat-sub')).map(text);
    expect(subs).toEqual(['115 plazas', '15 pasajeros a bordo', '1 en curso', '2 facturas']);
  });

  it('CA3_si una fuente falla su indicador muestra "—" y el resto funciona', async () => {
    sources.trips = failing;
    sources.invoices = failing;

    const page = await render();

    expect(stats(page)).toEqual([
      ['Vehículos', '2'],
      ['Viajes en curso', '—'],
      ['Incidencias abiertas', '5'],
      ['Facturado en noviembre 2026', '—'],
      ['Documentos por renovar', '0'],
    ]);
  });

  it('CA4_lista los viajes en curso con ruta, salida y pasajeros a bordo', async () => {
    const page = await render();

    const rows = Array.from(page.querySelectorAll('.trips li')).map(text);
    expect(rows.length).toBe(2);
    expect(rows[0]).toContain('Escolar Colegio Sol');
    expect(rows[0]).toContain('3 a bordo');
    expect(rows[1]).toContain('Polígono Fuente del Jarro');
  });

  it('CA4_un viaje cuya ruta se ha dado de baja se identifica igualmente', async () => {
    sources.trips = () => of([{ ...trips[0], routeName: '' }]);

    const page = await render();

    expect(text(page.querySelector('.trips li'))).toContain('Ruta dada de baja');
  });

  it('CA2_saludo y fecha van en hora de Madrid, como el periodo facturado', async () => {
    // 31/12/2026 23:30 UTC = 1/1/2027 00:30 en Madrid: el periodo ya es diciembre.
    vi.setSystemTime(new Date(Date.UTC(2026, 11, 31, 23, 30)));
    sources.invoices = () => of([]);

    const page = await render();

    expect(text(page)).toContain('Viernes, 1 de enero');
    expect(invoicesList).toHaveBeenCalledWith({ year: 2026, month: 12 });
  });

  it('CA4_sin viajes en curso lo dice', async () => {
    sources.trips = () => of([]);

    const page = await render();

    expect(text(page.querySelector('.trips-card'))).toContain('No hay viajes en curso');
  });

  it('CA5_lista como mucho 5 incidencias abiertas o en curso, la más reciente primero', async () => {
    const page = await render();

    const titles = Array.from(page.querySelectorAll('.pending li .pending-title')).map(text);
    expect(titles).toEqual(['Incidencia b', 'Incidencia a', 'Incidencia f', 'Incidencia e', 'Incidencia d']);
    expect(page.querySelector('.pending li .badge[data-status="InProgress"]')).not.toBeNull();
  });

  it('CA5_sin incidencias pendientes muestra "Nada pendiente"', async () => {
    sources.incidents = () => of([incident('c', 'Resolved', '2026-12-15T08:30:00Z')]);

    const page = await render();

    expect(text(page.querySelector('.pending-card'))).toContain('Nada pendiente');
  });
});
