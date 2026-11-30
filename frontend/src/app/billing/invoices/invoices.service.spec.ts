import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { InvoiceSummary } from './invoice';
import { InvoicesService } from './invoices.service';

describe('InvoicesService (spec 004)', () => {
  let service: InvoicesService;
  let http: HttpTestingController;

  const invoice: InvoiceSummary = {
    id: 'i1',
    number: '2026-0001',
    year: 2026,
    month: 10,
    customerId: 'c1',
    customerName: 'Colegio Sol',
    total: 1430,
    issuedAt: '2026-11-01T05:00:00Z',
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(InvoicesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CA14_lista todas las facturas con GET /api/billing/invoices', async () => {
    const result = firstValueFrom(service.list());

    http.expectOne({ method: 'GET', url: '/api/billing/invoices' }).flush([invoice]);

    expect(await result).toEqual([invoice]);
  });

  it('CA14_filtra por periodo con year y month en la query', async () => {
    const result = firstValueFrom(service.list({ year: 2026, month: 10 }));

    const req = http.expectOne((r) => r.url === '/api/billing/invoices');
    expect(req.request.params.get('year')).toBe('2026');
    expect(req.request.params.get('month')).toBe('10');
    req.flush([invoice]);

    expect(await result).toEqual([invoice]);
  });

  it('CA14_genera las facturas de un mes con POST /api/billing/invoices/generate', async () => {
    const result = firstValueFrom(service.generate({ year: 2026, month: 11 }));

    const req = http.expectOne({ method: 'POST', url: '/api/billing/invoices/generate' });
    expect(req.request.body).toEqual({ year: 2026, month: 11 });
    req.flush({ created: 2, skipped: 1 });

    expect(await result).toEqual({ created: 2, skipped: 1 });
  });

  it('CA14_descarga el PDF como Blob', async () => {
    const result = firstValueFrom(service.downloadPdf('i1'));

    const req = http.expectOne({ method: 'GET', url: '/api/billing/invoices/i1/pdf' });
    expect(req.request.responseType).toBe('blob');
    req.flush(new Blob(['%PDF'], { type: 'application/pdf' }));

    expect((await result).type).toBe('application/pdf');
  });
});
