import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { authInterceptor } from './auth.interceptor';
import { AuthService } from './auth.service';
import { SESSION_KEY } from './session';
import { fakeSession, storeSession } from './session.fixtures';

describe('authInterceptor (spec 012)', () => {
  let http: HttpTestingController;
  let client: HttpClient;
  let router: Router;
  let navigate: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    localStorage.clear();
    storeSession(fakeSession('Office'));
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    client = TestBed.inject(HttpClient);
    router = TestBed.inject(Router);
    navigate = vi.fn((_url: unknown) => Promise.resolve(true));
    router.navigateByUrl = navigate as unknown as Router['navigateByUrl'];
  });

  afterEach(() => http.verify());

  it('CA6_añade el bearer a las llamadas a /api', () => {
    client.get('/api/fleet/vehicles').subscribe();

    const req = http.expectOne('/api/fleet/vehicles');
    expect(req.request.headers.get('Authorization')).toBe('Bearer token-Office');
    req.flush([]);
  });

  it('CA6_no añade el bearer al login, al registro ni fuera de /api', () => {
    client.post('/api/auth/login', {}).subscribe();
    client.post('/api/tenants', {}).subscribe();
    client.get('/assets/logo.svg').subscribe();

    for (const url of ['/api/auth/login', '/api/tenants', '/assets/logo.svg']) {
      const req = http.expectOne(url);
      expect(req.request.headers.has('Authorization')).toBe(false);
      req.flush({});
    }
  });

  it('CA7_ante un 401 borra la sesión y lleva a /login con returnUrl y el aviso', async () => {
    vi.spyOn(router, 'url', 'get').mockReturnValue('/facturas');
    const auth = TestBed.inject(AuthService);

    const result = firstValueFrom(client.get('/api/billing/invoices')).catch((e: unknown) => e);
    http.expectOne('/api/billing/invoices').flush(null, { status: 401, statusText: 'Unauthorized' });
    await result;

    expect(auth.user()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
    const target = String(navigate.mock.calls.at(-1)?.[0]);
    expect(target).toBe('/login?returnUrl=%2Ffacturas&expired=1');
  });

  it('CA7_un 401 del propio login no redirige (son credenciales erróneas)', async () => {
    const result = firstValueFrom(client.post('/api/auth/login', {})).catch((e: unknown) => e);
    http.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });
    await result;

    expect(navigate).not.toHaveBeenCalled();
  });

  it('un 403 no cierra la sesión', async () => {
    const auth = TestBed.inject(AuthService);

    const result = firstValueFrom(client.get('/api/fleet/vehicles')).catch((e: unknown) => e);
    http.expectOne('/api/fleet/vehicles').flush(null, { status: 403, statusText: 'Forbidden' });
    await result;

    expect(auth.user()).not.toBeNull();
    expect(navigate).not.toHaveBeenCalled();
  });
});
