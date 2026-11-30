import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { CustomersService } from './customers.service';

/** Spec 018: cliente HTTP de /api/billing/customers. */
describe('CustomersService (spec 018)', () => {
  let http: HttpTestingController;
  let service: CustomersService;
  const body = { name: 'X', taxId: null, email: 'x@x.es', address: null, tariffs: [] };

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(CustomersService);
  });

  afterEach(() => http.verify());

  it('CA2_lista con GET /api/billing/customers', () => {
    service.list().subscribe();
    http.expectOne({ method: 'GET', url: '/api/billing/customers' }).flush([]);
  });

  it('CA3_crea con POST /api/billing/customers', () => {
    service.create(body).subscribe();
    const req = http.expectOne({ method: 'POST', url: '/api/billing/customers' });
    expect(req.request.body).toEqual(body);
    req.flush({});
  });

  it('CA4_edita con PUT /api/billing/customers/{id}', () => {
    service.update('c1', body).subscribe();
    http.expectOne({ method: 'PUT', url: '/api/billing/customers/c1' }).flush({});
  });
});
