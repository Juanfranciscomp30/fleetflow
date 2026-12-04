import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { Customer } from '../customers/customer';
import { CustomersService } from '../customers/customers.service';
import { Quote, QuoteStatus } from './quote';
import { QuotesPage } from './quotes-page';
import { QuotesService } from './quotes.service';

function quote(id: string, status: QuoteStatus, number: string | null, total = 826.1): Quote {
  return {
    id,
    number,
    status,
    customerId: 'c1',
    customerName: 'Colegio Sol',
    serviceDate: '2027-01-20',
    origin: 'Valencia',
    destination: 'Teruel',
    passengers: 50,
    lines: [{ concept: 'Autocar', quantity: 1, unitPrice: 751, amount: 751 }],
    vatRate: 10,
    subtotal: 751,
    vatAmount: 75.1,
    total,
    validUntil: '2027-01-14',
    createdAt: '2026-12-15T10:00:00Z',
    sentAt: number ? '2026-12-15T10:05:00Z' : null,
    invoiceId: status === 'Invoiced' ? 'i1' : null,
  };
}

describe('QuotesPage (spec 024, CA-9)', () => {
  const quotes: Quote[] = [
    quote('q1', 'Draft', null),
    quote('q2', 'Sent', 'P-2026-0002'),
    quote('q3', 'Accepted', 'P-2026-0001'),
    quote('q4', 'Invoiced', 'P-2025-0009'),
  ];
  const customers: Customer[] = [
    { id: 'c1', name: 'Colegio Sol', taxId: null, email: 'sol@example.com', address: null, tariffs: [] },
  ];

  let service: Record<'list' | 'create' | 'update' | 'send' | 'changeStatus' | 'invoice' | 'downloadPdf', ReturnType<typeof vi.fn>>;
  let fixture: ComponentFixture<QuotesPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    service = {
      list: vi.fn(() => of(quotes)),
      create: vi.fn(() => of(quote('q9', 'Draft', null))),
      update: vi.fn(() => of(quote('q1', 'Draft', null))),
      send: vi.fn(() => of(quote('q1', 'Sent', 'P-2026-0003'))),
      changeStatus: vi.fn(() => of(quote('q2', 'Accepted', 'P-2026-0002'))),
      invoice: vi.fn(() => of({ invoiceId: 'i2', number: '2026-0007' })),
      downloadPdf: vi.fn(() => of(new Blob(['%PDF'], { type: 'application/pdf' }))),
    };

    await TestBed.configureTestingModule({
      imports: [QuotesPage],
      providers: [
        { provide: QuotesService, useValue: service },
        { provide: CustomersService, useValue: { list: vi.fn(() => of(customers)) } },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(QuotesPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  const row = (index: number) => page.querySelectorAll('tbody tr')[index] as HTMLElement;
  const buttons = (index: number) =>
    Array.from(row(index).querySelectorAll('button')).map((b) => b.textContent?.trim());
  const click = (index: number, text: string) =>
    Array.from(row(index).querySelectorAll('button'))
      .find((b) => b.textContent?.trim().startsWith(text))!
      .click();
  const type = (selector: string, value: string) => {
    const input = page.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
    input.value = value;
    input.dispatchEvent(new Event(input instanceof HTMLSelectElement ? 'change' : 'input'));
  };

  it('CA9_lista los presupuestos con su número, cliente, total y un chip de estado', () => {
    const chips = Array.from(page.querySelectorAll('tbody .badge')).map((b) => [
      b.getAttribute('data-status'),
      b.textContent?.trim(),
    ]);

    expect(chips).toEqual([
      ['Draft', 'Borrador'],
      ['Sent', 'Enviado'],
      ['Accepted', 'Aceptado'],
      ['Invoiced', 'Facturado'],
    ]);
    expect(row(1).textContent).toContain('P-2026-0002');
    expect(row(1).textContent).toContain('Colegio Sol');
    expect(row(1).textContent).toContain('826,10 €');
  });

  it('CA9_muestra Enviar, Aceptar, Rechazar y Facturar según el estado', () => {
    expect(buttons(0)).toEqual(expect.arrayContaining(['Editar', 'Enviar']));
    expect(buttons(0)).not.toContain('Facturar');
    expect(buttons(1)).toEqual(expect.arrayContaining(['Aceptar', 'Rechazar', 'PDF']));
    expect(buttons(1)).not.toContain('Enviar');
    expect(buttons(2)).toEqual(expect.arrayContaining(['Facturar', 'PDF']));
    expect(buttons(2)).not.toContain('Aceptar');
    expect(buttons(3)).toEqual(['PDF']);
  });

  it('CA9_los botones llaman a la API y recargan el listado', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    click(0, 'Enviar');
    click(1, 'Aceptar');
    click(1, 'Rechazar');
    click(2, 'Facturar');
    await fixture.whenStable();

    expect(service.send).toHaveBeenCalledWith('q1');
    expect(service.changeStatus).toHaveBeenCalledWith('q2', 'Accepted');
    expect(service.changeStatus).toHaveBeenCalledWith('q2', 'Rejected');
    expect(service.invoice).toHaveBeenCalledWith('q3');
    expect(service.list.mock.calls.length).toBeGreaterThan(1);
  });

  it('CA9_filtra por estado', async () => {
    type('select[name="statusFilter"]', 'Sent');
    await fixture.whenStable();

    expect(service.list).toHaveBeenLastCalledWith('Sent');
  });

  it('CA9_el formulario tiene líneas y calcula el total en vivo', async () => {
    type('input[name="lineConcept-0"]', 'Autocar');
    type('input[name="lineQuantity-0"]', '1');
    type('input[name="lineUnitPrice-0"]', '600');
    (Array.from(page.querySelectorAll('button')).find((b) => b.textContent?.includes('Añadir línea')) as HTMLButtonElement).click();
    await fixture.whenStable();
    type('input[name="lineConcept-1"]', 'Guía');
    type('input[name="lineQuantity-1"]', '2');
    type('input[name="lineUnitPrice-1"]', '75.5');
    await fixture.whenStable();

    const totals = page.querySelector('.quote-totals')!.textContent!.replace(/\s+/g, ' ');
    expect(totals).toContain('751,00 €');
    expect(totals).toContain('75,10 €');
    expect(totals).toContain('826,10 €');
  });

  it('CA9_guarda el presupuesto con POST', async () => {
    type('select[name="customerId"]', 'c1');
    type('input[name="serviceDate"]', '2027-01-20');
    type('input[name="origin"]', 'Valencia');
    type('input[name="destination"]', 'Teruel');
    type('input[name="passengers"]', '50');
    type('input[name="lineConcept-0"]', 'Autocar');
    type('input[name="lineQuantity-0"]', '1');
    type('input[name="lineUnitPrice-0"]', '600');
    await fixture.whenStable();

    page.querySelector<HTMLFormElement>('form')!.dispatchEvent(new Event('submit'));
    await fixture.whenStable();

    expect(service.create).toHaveBeenCalledWith({
      customerId: 'c1',
      serviceDate: '2027-01-20',
      origin: 'Valencia',
      destination: 'Teruel',
      passengers: 50,
      lines: [{ concept: 'Autocar', quantity: 1, unitPrice: 600 }],
      vatRate: 10,
      validUntil: null,
    });
  });
});
