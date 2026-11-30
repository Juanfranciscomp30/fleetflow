import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { InvoiceSummary } from './invoice';
import { InvoicesPage } from './invoices-page';
import { InvoicesService } from './invoices.service';

describe('InvoicesPage (spec 004, CA-14)', () => {
  const invoices: InvoiceSummary[] = [
    { id: 'i2', number: '2026-0002', year: 2026, month: 10, customerId: 'c1', customerName: 'Colegio Sol', total: 1430, issuedAt: '2026-11-01T05:00:00Z' },
    { id: 'i1', number: '2026-0001', year: 2026, month: 9, customerId: 'c2', customerName: 'Empresa Luna', total: 2200.5, issuedAt: '2026-10-01T05:00:00Z' },
  ];

  let service: {
    list: ReturnType<typeof vi.fn>;
    generate: ReturnType<typeof vi.fn>;
    downloadPdf: ReturnType<typeof vi.fn>;
  };
  let fixture: ComponentFixture<InvoicesPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(new Date(2026, 11, 15)); // 15/12/2026: el mes anterior es noviembre

    service = {
      list: vi.fn(() => of(invoices)),
      generate: vi.fn(() => of({ created: 2, skipped: 0 })),
      downloadPdf: vi.fn(() => of(new Blob(['%PDF'], { type: 'application/pdf' }))),
    };

    await TestBed.configureTestingModule({
      imports: [InvoicesPage],
      providers: [{ provide: InvoicesService, useValue: service }],
    }).compileComponents();

    fixture = TestBed.createComponent(InvoicesPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  afterEach(() => vi.useRealTimers());

  const rows = () =>
    Array.from(page.querySelectorAll('tbody tr')).map((tr) =>
      Array.from(tr.querySelectorAll('td'))
        .slice(0, 4)
        .map((td) => td.textContent?.replace(/\s+/g, ' ').trim()),
    );

  const click = (text: string, row?: number) => {
    const scope = row === undefined ? page : page.querySelectorAll('tbody tr')[row];
    const button = Array.from(scope.querySelectorAll('button')).find((b) => b.textContent?.trim().startsWith(text));
    button!.click();
  };

  it('CA14_muestra número, periodo, cliente y total de las facturas', () => {
    expect(rows()).toEqual([
      ['2026-0002', '10/2026', 'Colegio Sol', '1.430,00 €'],
      ['2026-0001', '09/2026', 'Empresa Luna', '2.200,50 €'],
    ]);
  });

  it('CA14_muestra un aviso cuando no hay facturas', async () => {
    service.list.mockReturnValue(of([]));
    fixture = TestBed.createComponent(InvoicesPage);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Todavía no hay facturas');
  });

  it('CA14_filtra por periodo', async () => {
    const input = page.querySelector<HTMLInputElement>('input[name="period"]')!;
    input.value = '2026-10';
    input.dispatchEvent(new Event('change'));
    await fixture.whenStable();

    expect(service.list).toHaveBeenLastCalledWith({ year: 2026, month: 10 });
  });

  it('CA14_descarga el PDF de una factura', async () => {
    const createObjectURL = vi.fn(() => 'blob:factura');
    const revokeObjectURL = vi.fn();
    vi.stubGlobal('URL', Object.assign(URL, { createObjectURL, revokeObjectURL }));
    const anchorClick = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => {});

    click('Descargar PDF', 0);
    await fixture.whenStable();

    expect(service.downloadPdf).toHaveBeenCalledWith('i2');
    expect(createObjectURL).toHaveBeenCalled();
    expect(anchorClick).toHaveBeenCalled();
    vi.unstubAllGlobals();
  });

  it('CA14_lanza la facturación del mes anterior y recarga el listado', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    click('Facturar noviembre 2026');
    await fixture.whenStable();

    expect(service.generate).toHaveBeenCalledWith({ year: 2026, month: 11 });
    expect(page.textContent).toContain('2 facturas emitidas');
    expect(service.list).toHaveBeenCalledTimes(2);
  });

  it('CA14_avisa si el usuario no es administrador (403)', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    service.generate.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 403 })));

    click('Facturar noviembre 2026');
    await fixture.whenStable();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain('Solo un administrador');
  });

  it('CA14_avisa si faltan los datos fiscales (409)', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    service.generate.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));

    click('Facturar noviembre 2026');
    await fixture.whenStable();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain('datos fiscales');
  });
});
