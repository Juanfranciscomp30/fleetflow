import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ProfileService } from './profile.service';

/** Spec 018, CA-7: cliente HTTP de /api/billing/profile. */
describe('ProfileService (spec 018)', () => {
  let http: HttpTestingController;
  let service: ProfileService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(ProfileService);
  });

  afterEach(() => http.verify());

  it('CA7_un 404 significa que aún no hay datos fiscales (null)', () => {
    let result: unknown = 'sin respuesta';
    service.get().subscribe((profile) => (result = profile));
    http
      .expectOne({ method: 'GET', url: '/api/billing/profile' })
      .flush(null, { status: 404, statusText: 'Not Found' });

    expect(result).toBeNull();
  });

  it('CA7_guarda con PUT /api/billing/profile', () => {
    const body = { legalName: 'A', taxId: 'B', address: 'C', email: null };
    service.save(body).subscribe();
    const req = http.expectOne({ method: 'PUT', url: '/api/billing/profile' });
    expect(req.request.body).toEqual(body);
    req.flush(body);
  });
});
