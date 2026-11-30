import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { trimmedEmail } from '../trimmed-email.validator';
import { Router, RouterLink } from '@angular/router';
import { AuthService, RegisteredButLoginFailedError } from '../../core/auth.service';
import { BrandPanel } from '../brand-panel';

/** Misma política de contraseña que Tenants (spec 01): 8+ caracteres con mayúscula, minúscula y dígito. */
const PASSWORD_POLICY = /^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$/;

/** Alta pública de empresa con su administrador (spec 012, CA-14 y CA-15). */
@Component({
  selector: 'app-register-page',
  imports: [ReactiveFormsModule, RouterLink, BrandPanel],
  templateUrl: './register-page.html',
  styleUrl: '../auth-card.scss',
})
export class RegisterPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);

  protected readonly error = signal<string | null>(null);
  protected readonly sending = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    companyName: ['', [Validators.required, Validators.maxLength(200)]],
    taxId: ['', [Validators.required, Validators.maxLength(20)]],
    adminFullName: ['', [Validators.required, Validators.maxLength(200)]],
    adminEmail: ['', [Validators.required, trimmedEmail]],
    adminPassword: ['', [Validators.required, Validators.pattern(PASSWORD_POLICY)]],
  });

  protected submit(): void {
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const data = this.form.getRawValue();
    this.sending.set(true);
    this.error.set(null);

    this.auth
      .register({
        companyName: data.companyName.trim(),
        taxId: data.taxId.trim(),
        adminFullName: data.adminFullName.trim(),
        adminEmail: data.adminEmail.trim(),
        adminPassword: data.adminPassword,
      })
      .subscribe({
        next: () => {
          this.sending.set(false);
          void this.router.navigateByUrl(this.auth.homeUrl());
        },
        error: (err: unknown) => {
          this.sending.set(false);
          this.error.set(describe(err));
        },
      });
  }
}

/** Traduce los errores de POST /api/tenants (ProblemDetails) a un mensaje. */
function describe(err: unknown): string {
  if (err instanceof RegisteredButLoginFailedError) {
    return 'La empresa se ha creado, pero no se ha podido iniciar sesión. Entra desde "Iniciar sesión".';
  }
  if (!(err instanceof HttpErrorResponse)) {
    return 'Error inesperado.';
  }

  switch (err.status) {
    case 400: {
      const errors = (err.error?.errors ?? {}) as Record<string, string[]>;
      return Object.values(errors).flat().join(' ') || err.error?.detail || 'Datos no válidos.';
    }
    case 409:
      return err.error?.detail || 'Ese CIF o email ya está registrado.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
