import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ComplianceDocument } from './compliance-document';
import { ComplianceDocumentsService } from './compliance-documents.service';
import { VehicleDocuments } from './vehicle-documents';

/** Spec 022, CA-8: la ficha del vehículo muestra sus documentos con chip rojo, ámbar o verde. */
describe('VehicleDocuments (spec 022)', () => {
  const vehicle = { id: 'v1', plate: '1111AAA', brand: 'Mercedes', model: 'Tourismo', seats: 55 };
  const doc = (
    id: string,
    type: ComplianceDocument['type'],
    status: ComplianceDocument['status'],
    daysLeft: number,
    expiresOn: string,
  ): ComplianceDocument => ({
    id,
    type,
    vehicleId: 'v1',
    vehiclePlate: '1111AAA',
    driverUserId: null,
    reference: `REF-${id}`,
    expiresOn,
    status,
    daysLeft,
  });

  let service: Record<string, ReturnType<typeof vi.fn>>;

  async function render(documents: ComplianceDocument[]): Promise<HTMLElement> {
    service = {
      list: vi.fn(() => of(documents)),
      create: vi.fn(() => of(documents[0])),
      update: vi.fn(() => of(documents[0])),
      delete: vi.fn(() => of(undefined)),
    };
    await TestBed.configureTestingModule({
      imports: [VehicleDocuments],
      providers: [{ provide: ComplianceDocumentsService, useValue: service }],
    }).compileComponents();
    const fixture = TestBed.createComponent(VehicleDocuments);
    fixture.componentRef.setInput('vehicle', vehicle);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const text = (el: Element | null) => el?.textContent?.replace(/\s+/g, ' ').trim() ?? '';

  it('CA8_muestra los documentos del vehículo con chip rojo, ámbar o verde', async () => {
    const page = await render([
      doc('d1', 'Itv', 'Expired', -3, '2026-12-12'),
      doc('d2', 'Insurance', 'Expiring', 12, '2026-12-27'),
      doc('d3', 'Tachograph', 'Ok', 200, '2027-07-03'),
    ]);

    expect(service['list']).toHaveBeenCalledWith({ vehicleId: 'v1' });
    const rows = Array.from(page.querySelectorAll('.documents li'));
    expect(rows.map((r) => text(r.querySelector('.doc-type')))).toEqual([
      'ITV',
      'Seguro',
      'Tacógrafo',
    ]);
    const chips = rows.map((r) => r.querySelector('.badge'));
    expect(chips.map((c) => c?.getAttribute('data-tone'))).toEqual([
      'danger',
      'warning',
      'success',
    ]);
    expect(chips.map(text)).toEqual(['Caducado', 'Caduca en 12 días', 'Al día']);
    expect(text(rows[0])).toContain('12/12/2026');
    expect(text(rows[0])).toContain('REF-d1');
  });

  it('CA8_un documento que caduca hoy se ve en ámbar como "Caduca hoy"', async () => {
    const page = await render([doc('d1', 'Itv', 'Expiring', 0, '2026-12-15')]);

    const chip = page.querySelector('.documents li .badge');
    expect(chip?.getAttribute('data-tone')).toBe('warning');
    expect(text(chip)).toBe('Caduca hoy');
  });

  it('CA8_sin documentos lo dice', async () => {
    const page = await render([]);

    expect(text(page)).toContain('Sin documentos');
  });
});
