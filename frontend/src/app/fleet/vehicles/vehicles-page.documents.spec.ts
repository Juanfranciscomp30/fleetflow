import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ComplianceDocumentsService } from '../documents/compliance-documents.service';
import { Vehicle } from './vehicle';
import { VehiclesPage } from './vehicles-page';
import { VehiclesService } from './vehicles.service';

/** Spec 022, CA-8: desde la tabla de Flota se abre la ficha de documentos de cada vehículo. */
describe('VehiclesPage: ficha de documentos (spec 022)', () => {
  const vehicles: Vehicle[] = [
    { id: 'v1', plate: '1111AAA', brand: 'Mercedes', model: 'Tourismo', seats: 55 },
    { id: 'v2', plate: '2222BBB', brand: 'Volvo', model: '9700', seats: 60 },
  ];

  it('CA8_el botón Documentos abre la ficha del vehículo con sus documentos', async () => {
    const list = vi.fn(() =>
      of([
        {
          id: 'd1',
          type: 'Itv',
          vehicleId: 'v2',
          vehiclePlate: '2222BBB',
          driverUserId: null,
          reference: null,
          expiresOn: '2026-12-12',
          status: 'Expired',
          daysLeft: -3,
        },
      ]),
    );
    await TestBed.configureTestingModule({
      imports: [VehiclesPage],
      providers: [
        { provide: VehiclesService, useValue: { list: vi.fn(() => of(vehicles)) } },
        { provide: ComplianceDocumentsService, useValue: { list } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(VehiclesPage);
    const page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();

    const row = page.querySelectorAll('tbody tr')[1];
    Array.from(row.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Documentos')!
      .click();
    await fixture.whenStable();

    const sheet = page.querySelector('app-vehicle-documents');
    expect(sheet).not.toBeNull();
    expect(sheet?.textContent).toContain('2222BBB');
    expect(list).toHaveBeenCalledWith({ vehicleId: 'v2' });
    expect(sheet?.querySelector('.badge[data-tone="danger"]')?.textContent?.trim()).toBe(
      'Caducado',
    );
  });
});
