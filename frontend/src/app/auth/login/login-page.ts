import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { trimmedEmail } from '../trimmed-email.validator';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { AuthService, UnknownRoleError } from '../../core/auth.service';
import { safeReturnUrl } from '../../core/session';
import { BrandPanel } from '../brand-panel';

/** Pantalla de inicio de sesión (spec 012, CA-2 a CA-5 y CA-7). */
@Component({
  selector: 'app-login-page',
  imports: [ReactiveFormsModule, RouterLink, BrandPanel],
  templateUrl: './login-page.html',
  styleUrl: '../auth-card.scss',
})
export class LoginPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly query = inject(ActivatedRoute).snapshot.queryParamMap;

  protected readonly expired = this.query.get('expired') === '1';
  protected readonly error = signal<string | null>(null);
  protected readonly sending = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    email: ['', [Validators.required, trimmedEmail]],
    password: ['', Validators.required],
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const { email, password } = this.form.getRawValue();
    this.sending.set(true);
    this.error.set(null);

    this.auth.login(email.trim(), password).subscribe({
      next: () => {
        this.sending.set(false);
        void this.router.navigateByUrl(
          safeReturnUrl(this.query.get('returnUrl')) ?? this.auth.homeUrl(),
        );
      },
      error: (err: unknown) => {
        this.sending.set(false);
        this.error.set(describe(err));
      },
    });
  }
}

function describe(err: unknown): string {
  if (err instanceof UnknownRoleError) {
    return 'Tu usuario no tiene acceso a esta aplicación.';
  }
  if (!(err instanceof HttpErrorResponse)) {
    return 'Error inesperado.';
  }

  switch (err.status) {
    case 400:
    case 401:
      return 'Email o contraseña incorrectos.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
