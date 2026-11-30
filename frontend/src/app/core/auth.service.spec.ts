import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { AuthService } from './auth.service';
import { Me, SESSION_KEY } from './session';
import { fakeSession, storeSession } from './session.fixtures';

describe('AuthService (spec 012)', () => {
  let http: HttpTestingController;
  let navigate: ReturnType<typeof vi.fn>;

  const me: Me = {
    userId: 'u1',
    email: 'ana@acme.es',
    fullName: 'Ana Pérez',
    role: 'Office',
    tenantId: 't1',
    companyName: 'Autocares Acme',
  };

  function setup(): AuthService {
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    navigate = vi.fn((_url: unknown) => Promise.resolve(true));
    router.navigateByUrl = navigate as unknown as Router['navigateByUrl'];
    return TestBed.inject(AuthService);
  }

  const navigatedTo = () => String(navigate.mock.calls.at(-1)?.[0]);

  beforeEach(() => localStorage.clear());
  afterEach(() => {
    vi.useRealTimers();
    http.verify();
  });

  it('CA2_tras el login guarda token, caducidad y perfil de /api/me', async () => {
    const auth = setup();
    const expiresAt = new Date(Date.now() + 3_600_000).toISOString();

    const result = firstValueFrom(auth.login('ana@acme.es', 'Secreta123'));

    const login = http.expectOne('/api/auth/login');
    expect(login.request.method).toBe('POST');
    expect(login.request.body).toEqual({ email: 'ana@acme.es', password: 'Secreta123' });
    login.flush({ accessToken: 'jwt-1', expiresAt });

    const profile = http.expectOne('/api/me');
    expect(profile.request.headers.get('Authorization')).toBe('Bearer jwt-1');
    profile.flush(me);

    const session = await result;
    expect(session).toEqual({ accessToken: 'jwt-1', expiresAt, user: me });
    expect(auth.user()).toEqual(me);
    expect(JSON.parse(localStorage.getItem(SESSION_KEY)!)).toEqual(session);
    expect(auth.homeUrl()).toBe('/flota');
  });

  it('CA3_un login fallido no deja sesión', async () => {
    const auth = setup();

    const result = firstValueFrom(auth.login('ana@acme.es', 'mala')).catch((e: unknown) => e);
    http.expectOne('/api/auth/login').flush(null, { status: 401, statusText: 'Unauthorized' });

    await result;
    expect(auth.user()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
  });

  it('CA8_descarta al arrancar una sesión ya caducada', () => {
    storeSession(fakeSession('Admin', -1000));

    const auth = setup();

    expect(auth.user()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
  });

  it('CA8_recupera al arrancar una sesión vigente', () => {
    const session = storeSession(fakeSession('Driver'));

    const auth = setup();

    expect(auth.user()).toEqual(session.user);
    expect(auth.homeUrl()).toBe('/incidencias');
  });

  it('CA9_al llegar expiresAt cierra la sesión y lleva a /login con el aviso', () => {
    vi.useFakeTimers();
    storeSession(fakeSession('Admin', 5_000));
    const auth = setup();

    vi.advanceTimersByTime(4_000);
    expect(auth.user()).not.toBeNull();

    vi.advanceTimersByTime(1_001);
    expect(auth.user()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
    expect(navigatedTo()).toContain('/login?');
    expect(navigatedTo()).toContain('expired=1');
  });

  it('CA9_validUser descarta la sesión si el reloj ya pasó expiresAt (p. ej. tras suspender el portátil)', () => {
    vi.useFakeTimers();
    storeSession(fakeSession('Admin', 5_000));
    const auth = setup();

    vi.setSystemTime(Date.now() + 10_000);

    expect(auth.validUser()).toBeNull();
    expect(auth.user()).toBeNull();
  });

  it('CA10_logout borra la sesión y lleva a /login', () => {
    storeSession(fakeSession('Admin'));
    const auth = setup();

    auth.logout();

    expect(auth.user()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
    expect(navigatedTo()).toBe('/login');
  });

  it('CA14_register crea la empresa y entra con el admin', async () => {
    const auth = setup();
    const data = {
      companyName: 'Autocares Acme',
      taxId: 'B12345678',
      adminFullName: 'Ana Pérez',
      adminEmail: 'ana@acme.es',
      adminPassword: 'Secreta123',
    };

    const result = firstValueFrom(auth.register(data));

    const register = http.expectOne('/api/tenants');
    expect(register.request.method).toBe('POST');
    expect(register.request.body).toEqual(data);
    register.flush({ tenantId: 't1', adminUserId: 'u1' }, { status: 201, statusText: 'Created' });

    const login = http.expectOne('/api/auth/login');
    expect(login.request.body).toEqual({ email: 'ana@acme.es', password: 'Secreta123' });
    login.flush({ accessToken: 'jwt-1', expiresAt: new Date(Date.now() + 3_600_000).toISOString() });
    http.expectOne('/api/me').flush({ ...me, role: 'Admin' });

    const session = await result;
    expect(session.user.role).toBe('Admin');
    expect(auth.homeUrl()).toBe('/flota');
  });
});
