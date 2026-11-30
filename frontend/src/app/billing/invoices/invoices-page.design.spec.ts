import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { emptyState, stats } from '../../design/page.test-helpers';
import { InvoiceSummary } from './invoice';
import { InvoicesPage } from './invoices-page';
import { InvoicesService } from './invoices.service';

/** Spec 014, CA-6, CA-7 y CA-8 en Facturas. */
describe('InvoicesPage: diseño (spec 014)', () => {
  async function render(list: () => unknown): Promise<HTMLElement> {
    await TestBed.configureTestingModule({
      imports: [InvoicesPage],
      providers: [{ provide: InvoicesService, useValue: { list: vi.fn(list) } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('CA6_mientras carga muestra el esqueleto con role="status"', async () => {
    const page = await render(() => new Subject<InvoiceSummary[]>());

    expect(page.querySelector('.skeleton[role="status"]')?.textContent).toContain('Cargando…');
  });

  it('CA7_sin facturas muestra el estado vacío', async () => {
    const page = await render(() => of([]));

    expect(emptyState(page)).toEqual({
      icon: true,
      title: 'Todavía no hay facturas',
      text: expect.stringContaining('día 1'),
    });
  });

  it('CA8_resume el número de facturas y el importe total', async () => {
    const page = await render(() =>
      of<InvoiceSummary[]>([
        { id: 'i2', number: '2026-0002', year: 2026, month: 10, customerId: 'c1', customerName: 'Colegio Sol', total: 1430, issuedAt: '2026-11-01T05:00:00Z' },
        { id: 'i1', number: '2026-0001', year: 2026, month: 9, customerId: 'c2', customerName: 'Empresa Luna', total: 2200.5, issuedAt: '2026-10-01T05:00:00Z' },
      ]),
    );

    expect(stats(page)).toEqual([
      ['Facturas', '2'],
      ['Importe total', '3.630,50 €'],
    ]);
  });
});
