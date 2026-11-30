import { HttpClient } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { map, Observable, switchMap, tap } from 'rxjs';
import { homeFor, Me, RegisterCompany, Session, SESSION_KEY } from './session';

interface LoginResponse {
  accessToken: string;
  expiresAt: string;
}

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
    }

    inject(DestroyRef).onDestroy(() => clearTimeout(this.expiryTimer));
  }

  /** POST /api/auth/login y después GET /api/me con ese token para conocer rol, nombre y empresa. */
  login(email: string, password: string): Observable<Session> {
    return this.http.post<LoginResponse>(LOGIN_URL, { email, password }).pipe(
      switchMap(({ accessToken, expiresAt }) =>
        this.http
          .get<Me>('/api/me', { headers: { Authorization: `Bearer ${accessToken}` } })
          .pipe(map((user): Session => ({ accessToken, expiresAt, user }))),
      ),
      tap((session) => {
        writeStoredSession(session);
        this.start(session);
      }),
    );
  }

  /** Alta pública de empresa + admin (POST /api/tenants) y login con ese admin. */
  register(data: RegisterCompany): Observable<Session> {
    return this.http
      .post<unknown>(REGISTER_URL, data)
      .pipe(switchMap(() => this.login(data.adminEmail, data.adminPassword)));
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
    this.expiryTimer = setTimeout(() => this.expire(this.router.url), Math.max(remaining, 0));
  }

  private clear(): void {
    clearTimeout(this.expiryTimer);
    this.current.set(null);
    removeStoredSession();
  }
}

function isExpired(session: Session): boolean {
  const expiresAt = new Date(session.expiresAt).getTime();
  return Number.isNaN(expiresAt) || expiresAt <= Date.now();
}

function readStoredSession(): Session | null {
  try {
    const raw = localStorage.getItem(SESSION_KEY);
    const session = raw ? (JSON.parse(raw) as Session) : null;
    return session?.accessToken && session.user?.role ? session : null;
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
