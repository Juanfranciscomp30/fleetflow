import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { quoteTotals, SaveQuote } from './quote';
import { QuotesService } from './quotes.service';

describe('QuotesService (spec 024)', () => {
  let service: QuotesService;
  let http: HttpTestingController;
  const url = '/api/billing/quotes';

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(QuotesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CA9_lista con GET y filtra por estado en la query', async () => {
    const all = firstValueFrom(service.list());
    http.expectOne({ method: 'GET', url }).flush([]);
    expect(await all).toEqual([]);

    const sent = firstValueFrom(service.list('Sent'));
    const req = http.expectOne((r) => r.url === url);
    expect(req.request.params.get('status')).toBe('Sent');
    req.flush([]);
    await sent;
  });

  it('CA9_crea, edita, envía, cambia de estado, factura y descarga el PDF', async () => {
    const body: SaveQuote = {
      customerId: 'c1',
      serviceDate: '2027-01-20',
      origin: 'Valencia',
      destination: 'Teruel',
      passengers: 50,
      lines: [{ concept: 'Autocar', quantity: 1, unitPrice: 600 }],
      vatRate: 10,
      validUntil: null,
    };

    void firstValueFrom(service.create(body));
    expect(http.expectOne({ method: 'POST', url }).request.body).toEqual(body);

    void firstValueFrom(service.update('q1', body));
    expect(http.expectOne({ method: 'PUT', url: `${url}/q1` }).request.body).toEqual(body);

    void firstValueFrom(service.send('q1'));
    http.expectOne({ method: 'POST', url: `${url}/q1/send` });

    void firstValueFrom(service.changeStatus('q1', 'Accepted'));
    expect(http.expectOne({ method: 'POST', url: `${url}/q1/status` }).request.body).toEqual({ status: 'Accepted' });

    void firstValueFrom(service.invoice('q1'));
    http.expectOne({ method: 'POST', url: `${url}/q1/invoice` });

    void firstValueFrom(service.downloadPdf('q1'));
    expect(http.expectOne({ method: 'GET', url: `${url}/q1/pdf` }).request.responseType).toBe('blob');
  });

  it('CA9_calcula base, IVA y total redondeando cada línea como el backend', () => {
    expect(
      quoteTotals(
        [
          { quantity: 1, unitPrice: 600 },
          { quantity: 2, unitPrice: 75.5 },
          { quantity: 3, unitPrice: 0.335 },
        ],
        10,
      ),
    ).toEqual({ subtotal: 752.01, vatAmount: 75.2, total: 827.21 });
  });
});
