import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable } from 'rxjs';
import { Me, RegisterCompany, Session } from './session';

/** Sesión del usuario: login, registro, caducidad y logout (spec 012). */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private readonly current = signal<Session | null>(null);

  readonly session = this.current.asReadonly();
  readonly user = computed<Me | null>(() => this.current()?.user ?? null);

  login(email: string, password: string): Observable<Session> {
    throw new Error('No implementado');
  }

  register(data: RegisterCompany): Observable<Session> {
    throw new Error('No implementado');
  }

  /** Borra la sesión si ya ha caducado. Devuelve el usuario si sigue siendo válida. */
  validUser(): Me | null {
    throw new Error('No implementado');
  }

  homeUrl(): string {
    throw new Error('No implementado');
  }

  logout(): void {
    throw new Error('No implementado');
  }

  /** Cierra la sesión por caducidad o 401 y lleva a /login con el aviso y el returnUrl. */
  expire(returnUrl?: string): void {
    throw new Error('No implementado');
  }
}
