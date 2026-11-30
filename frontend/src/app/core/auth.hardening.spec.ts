import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { authInterceptor } from './auth.interceptor';
import { AuthService, RegisteredButLoginFailedError, UnknownRoleError } from './auth.service';
import { SESSION_KEY } from './session';
import { fakeSession, storeSession } from './session.fixtures';

/** Casos límite de la sesión encontrados en la revisión de la PR (spec 012). */
describe('AuthService · casos límite (spec 012)', () => {
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.fn>;

  function setup(): AuthService {
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    navigate = vi.fn((_url: unknown) => Promise.resolve(true));
    TestBed.inject(Router).navigateByUrl = navigate as unknown as Router['navigateByUrl'];
    return TestBed.inject(AuthService);
  }

  /** JWT sin firmar con iat/exp: solo se lee el payload. */
  function jwt(iat: number, exp: number): string {
    const b64 = (o: object) =>
      btoa(JSON.stringify(o)).replace(/=+$/, '').replace(/\+/g, '-').replace(/\//g, '_');
    return `${b64({ alg: 'HS256' })}.${b64({ iat, exp })}.firma`;
  }

  const me = (role: string) => ({
    userId: 'u1',
    email: 'ana@acme.es',
    fullName: 'Ana',
    role,
    tenantId: 't1',
    companyName: 'Acme',
  });

  beforeEach(() => localStorage.clear());
  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  it('CA9_con el reloj del navegador adelantado, la caducidad se calcula con la duración del token', async () => {
    vi.useFakeTimers({ toFake: ['Date', 'setTimeout', 'clearTimeout'] });
    const auth = setup();
    // Servidor: emitido hace 0 s, dura 60 min. Navegador: 2 h por delante.
    const serverNow = Math.floor(Date.now() / 1000) - 2 * 3600;
    const token = jwt(serverNow, serverNow + 3600);

    const result = firstValueFrom(auth.login('ana@acme.es', 'Secreta123'));
    http
      .expectOne('/api/auth/login')
      .flush({ accessToken: token, expiresAt: new Date((serverNow + 3600) * 1000).toISOString() });
    http.expectOne('/api/me').flush(me('Admin'));
    const session = await result;

    vi.advanceTimersByTime(30 * 60 * 1000);
    expect(auth.validUser()).not.toBeNull();
    expect(new Date(session.expiresAt).getTime()).toBeGreaterThan(Date.now());
  });

  it('CA2_un rol desconocido no abre sesión', async () => {
    const auth = setup();

    const result = firstValueFrom(auth.login('ana@acme.es', 'Secreta123')).catch((e: unknown) => e);
    http
      .expectOne('/api/auth/login')
      .flush({ accessToken: 'jwt-1', expiresAt: new Date(Date.now() + 3_600_000).toISOString() });
    http.expectOne('/api/me').flush(me('Family'));

    expect(await result).toBeInstanceOf(UnknownRoleError);
    expect(auth.user()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
  });

  it('CA8_una sesión guardada con un rol desconocido se descarta al arrancar', () => {
    const session = fakeSession('Admin');
    storeSession({ ...session, user: { ...session.user, role: 'Family' as never } });

    const auth = setup();

    expect(auth.user()).toBeNull();
  });

  it('CA7_un 401 tardío de una sesión anterior no cierra la sesión nueva', async () => {
    storeSession(fakeSession('Office'));
    const auth = setup();
    const client = TestBed.inject(HttpClient);

    const late = firstValueFrom(client.get('/api/billing/invoices')).catch((e: unknown) => e);
    const req = http.expectOne('/api/billing/invoices');
    expect(req.request.headers.get('Authorization')).toBe('Bearer token-Office');

    // Mientras tanto, el usuario vuelve a entrar con otro token.
    const relogin = firstValueFrom(auth.login('ana@acme.es', 'Secreta123'));
    http
      .expectOne('/api/auth/login')
      .flush({
        accessToken: 'jwt-nuevo',
        expiresAt: new Date(Date.now() + 3_600_000).toISOString(),
      });
    http.expectOne('/api/me').flush(me('Office'));
    await relogin;

    req.flush(null, { status: 401, statusText: 'Unauthorized' });
    await late;

    expect(auth.session()?.accessToken).toBe('jwt-nuevo');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('CA14_si la empresa se crea pero el login posterior falla, lo indica con un error propio', async () => {
    const auth = setup();

    const result = firstValueFrom(
      auth.register({
        companyName: 'Acme',
        taxId: 'B12345678',
        adminFullName: 'Ana',
        adminEmail: 'ana@acme.es',
        adminPassword: 'Secreta123',
      }),
    ).catch((e: unknown) => e);
    http
      .expectOne('/api/tenants')
      .flush({ tenantId: 't1', adminUserId: 'u1' }, { status: 201, statusText: 'Created' });
    http.expectOne('/api/auth/login').flush(null, { status: 0, statusText: 'Unknown Error' });

    expect(await result).toBeInstanceOf(RegisteredButLoginFailedError);
  });

  it('CA9_si la sesión caduca mientras el portátil estaba suspendido, el guard muestra el aviso', async () => {
    vi.useFakeTimers({ toFake: ['Date'] });
    storeSession(fakeSession('Admin', 5_000));
    const auth = setup();
    vi.setSystemTime(Date.now() + 10_000);

    const { authGuard } = await import('./auth.guard');
    const result = TestBed.runInInjectionContext(() =>
      authGuard({ data: {} } as never, { url: '/facturas' } as never),
    );

    expect(String(result)).toBe('/login?returnUrl=%2Ffacturas&expired=1');
    expect(auth.user()).toBeNull();
  });

  it('cerrar sesión en otra pestaña la cierra también en esta', () => {
    storeSession(fakeSession('Admin'));
    const auth = setup();

    localStorage.removeItem(SESSION_KEY);
    window.dispatchEvent(new StorageEvent('storage', { key: SESSION_KEY, newValue: null }));

    expect(auth.user()).toBeNull();
    expect(navigate).toHaveBeenCalled();
  });
});
