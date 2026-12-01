import { HttpClient } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, map, Observable, switchMap, tap, throwError } from 'rxjs';
import { OfflineDataCache } from '../pwa/offline-data-cache';
import { homeFor, isRole, Me, RegisterCompany, Session, SESSION_KEY } from './session';

interface LoginResponse {
  accessToken: string;
  expiresAt: string;
}

/** /api/me devolvió un rol sin pantallas en la app (fuera del MVP). */
export class UnknownRoleError extends Error {
  constructor() {
    super('Rol sin acceso a la aplicación.');
    this.name = 'UnknownRoleError';
  }
}

/** POST /api/tenants fue bien, pero el login posterior no: la empresa ya existe. */
export class RegisteredButLoginFailedError extends Error {
  constructor(readonly inner?: unknown) {
    super('Empresa creada, pero no se pudo iniciar sesión.');
    this.name = 'RegisteredButLoginFailedError';
  }
}

/** Mayor retardo que admite setTimeout (unos 24,8 días). */
const MAX_TIMEOUT_MS = 2_147_483_647;

/** Peticiones que el interceptor no toca: no llevan bearer y un 401 suyo no cierra la sesión. */
export const LOGIN_URL = '/api/auth/login';
export const REGISTER_URL = '/api/tenants';

/**
 * Sesión del usuario (spec 012): login, registro, caducidad y logout.
 * La sesión vive en un signal y se copia en localStorage para sobrevivir a una recarga.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly offlineData = inject(OfflineDataCache);

  private readonly current = signal<Session | null>(null);
  private expiryTimer: ReturnType<typeof setTimeout> | undefined;

  readonly session = this.current.asReadonly();
  readonly user = computed<Me | null>(() => this.current()?.user ?? null);

  constructor() {
    const stored = readStoredSession();
    if (stored && !isExpired(stored)) {
      this.start(stored);
    } else {
      removeStoredSession();
      // Una sesión caducada sin logout también deja datos de Mi ruta guardados (spec 020, CA-9).
      void this.offlineData.clear();
    }

    // Login o logout en otra pestaña.
    const onStorage = (event: StorageEvent) => this.syncFromStorage(event);
    window.addEventListener('storage', onStorage);
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.expiryTimer);
      window.removeEventListener('storage', onStorage);
    });
  }

  /** POST /api/auth/login y después GET /api/me con ese token para conocer rol, nombre y empresa. */
  login(email: string, password: string): Observable<Session> {
    return this.http.post<LoginResponse>(LOGIN_URL, { email, password }).pipe(
      switchMap(({ accessToken, expiresAt }) =>
        this.http.get<Me>('/api/me', { headers: { Authorization: `Bearer ${accessToken}` } }).pipe(
          map((user): Session => {
            if (!isRole(user.role)) {
              throw new UnknownRoleError();
            }
            return { accessToken, expiresAt: localExpiry(accessToken, expiresAt), user };
          }),
        ),
      ),
      tap((session) => {
        // Nadie ve sin conexión los datos guardados de quien usó antes este navegador (spec 020, CA-9).
        void this.offlineData.clear();
        writeStoredSession(session);
        this.start(session);
      }),
    );
  }

  /** Alta pública de empresa + admin (POST /api/tenants) y login con ese admin. */
  register(data: RegisterCompany): Observable<Session> {
    return this.http
      .post<unknown>(REGISTER_URL, data)
      .pipe(
        switchMap(() =>
          this.login(data.adminEmail, data.adminPassword).pipe(
            catchError((err: unknown) => throwError(() => new RegisteredButLoginFailedError(err))),
          ),
        ),
      );
  }

  /** Borra la sesión si ya ha caducado (el temporizador puede no saltar con el portátil suspendido). */
  validUser(): Me | null {
    const session = this.current();
    if (session && isExpired(session)) {
      this.clear();
      return null;
    }

    return session?.user ?? null;
  }

  homeUrl(): string {
    const user = this.user();
    return user ? homeFor(user.role) : '/login';
  }

  logout(): void {
    this.clear();
    void this.router.navigateByUrl('/login');
  }

  /** Cierra la sesión por caducidad o 401 y lleva a /login con el aviso y la página a la que volver. */
  expire(returnUrl?: string): void {
    this.clear();
    const queryParams: Record<string, string> = {};
    if (returnUrl && returnUrl !== '/' && !returnUrl.startsWith('/login')) {
      queryParams['returnUrl'] = returnUrl;
    }
    queryParams['expired'] = '1';
    void this.router.navigateByUrl(this.router.createUrlTree(['/login'], { queryParams }));
  }

  private start(session: Session): void {
    this.current.set(session);
    clearTimeout(this.expiryTimer);
    const remaining = new Date(session.expiresAt).getTime() - Date.now();
    this.expiryTimer = setTimeout(
      () => {
        // Un plazo mayor que MAX_TIMEOUT_MS se trocea: se vuelve a programar hasta llegar a expiresAt.
        if (isExpired(session)) {
          this.expire(this.router.url);
        } else {
          this.start(session);
        }
      },
      Math.min(Math.max(remaining, 0), MAX_TIMEOUT_MS),
    );
  }

  private syncFromStorage(event: StorageEvent): void {
    if (event.key !== null && event.key !== SESSION_KEY) {
      return;
    }

    const stored = readStoredSession();
    if (stored && !isExpired(stored)) {
      if (stored.accessToken !== this.current()?.accessToken) {
        this.start(stored);
      }
    } else if (this.current()) {
      this.clear();
      void this.router.navigateByUrl('/login');
    }
  }

  private clear(): void {
    clearTimeout(this.expiryTimer);
    this.current.set(null);
    removeStoredSession();
    // Datos de Mi ruta guardados para usar sin conexión (spec 020, CA-9).
    void this.offlineData.clear();
  }
}

function isExpired(session: Session): boolean {
  const expiresAt = new Date(session.expiresAt).getTime();
  return Number.isNaN(expiresAt) || expiresAt <= Date.now();
}

/**
 * Caducidad en la hora del navegador: ahora + duración del token (exp - iat).
 * Así un reloj local desfasado no deja la sesión caducada nada más entrar. Si el token no se puede leer, se usa la de la API.
 */
function localExpiry(token: string, serverExpiresAt: string): string {
  try {
    const payload = token.split('.')[1].replace(/-/g, '+').replace(/_/g, '/');
    const { iat, exp } = JSON.parse(atob(payload)) as { iat?: unknown; exp?: unknown };
    if (typeof iat === 'number' && typeof exp === 'number' && exp > iat) {
      return new Date(Date.now() + (exp - iat) * 1000).toISOString();
    }
  } catch {
    // Token opaco: se usa expiresAt tal cual.
  }
  return serverExpiresAt;
}

function readStoredSession(): Session | null {
  try {
    const raw = localStorage.getItem(SESSION_KEY);
    const session = raw ? (JSON.parse(raw) as Session) : null;
    return session?.accessToken && isRole(session.user?.role) ? session : null;
  } catch {
    return null;
  }
}

function writeStoredSession(session: Session): void {
  try {
    localStorage.setItem(SESSION_KEY, JSON.stringify(session));
  } catch {
    // Sin localStorage (modo privado estricto) la sesión dura lo que la pestaña.
  }
}

function removeStoredSession(): void {
  try {
    localStorage.removeItem(SESSION_KEY);
    localStorage.removeItem('fleetflow.token'); // Token provisional anterior a la spec 012.
  } catch {
    // Nada que borrar.
  }
}
