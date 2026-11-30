import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { AuthService } from '../../core/auth.service';
import { Icon } from '../../design/icon';
import { ToastService } from '../../design/toast.service';
import { ProfileService } from './profile.service';

/** Datos fiscales de la empresa que aparecen en las facturas (spec 018, CA-7). */
@Component({
  selector: 'app-profile-page',
  imports: [ReactiveFormsModule, Icon],
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.scss',
})
export class ProfilePage implements OnInit {
  private readonly service = inject(ProfileService);
  private readonly toasts = inject(ToastService);
  private readonly auth = inject(AuthService);

  /** Solo Admin puede guardarlos (PUT /api/billing/profile). */
  protected readonly canEdit = computed(() => this.auth.user()?.role === 'Admin');
  protected readonly loading = signal(true);
  protected readonly missing = signal(false);
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);
  /** La carga falló (no es un 404): no se deja guardar para no pisar datos que no se han visto. */
  protected readonly failed = signal(false);

  protected readonly form = inject(NonNullableFormBuilder).group({
    legalName: ['', [Validators.required, Validators.maxLength(200)]],
    taxId: ['', [Validators.required, Validators.maxLength(20)]],
    address: ['', [Validators.required, Validators.maxLength(300)]],
    email: ['', Validators.email],
  });

  ngOnInit(): void {
    this.load();
  }

  protected load(): void {
    this.loading.set(true);
    this.failed.set(false);
    this.error.set(null);
    this.form.disable();
    this.service.get().subscribe({
      next: (profile) => {
        this.loading.set(false);
        this.missing.set(profile === null);
        if (profile) {
          this.form.patchValue({ ...profile, email: profile.email ?? '' });
        }
        if (this.canEdit()) {
          this.form.enable();
        }
      },
      error: (err: unknown) => {
        this.loading.set(false);
        this.failed.set(true);
        this.error.set(describe(err));
      },
    });
  }

  protected save(): void {
    if (this.failed() || !this.canEdit()) {
      return;
    }
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    const value = this.form.getRawValue();
    this.saving.set(true);
    this.service
      .save({
        legalName: value.legalName.trim(),
        taxId: value.taxId.trim(),
        address: value.address.trim(),
        email: value.email.trim() || null,
      })
      .subscribe({
        next: () => {
          this.saving.set(false);
          this.missing.set(false);
          this.error.set(null);
          this.toasts.success('Datos fiscales guardados.');
        },
        error: (err: unknown) => {
          this.saving.set(false);
          this.error.set(describe(err));
        },
      });
  }
}

function describe(err: unknown): string {
  if (!(err instanceof HttpErrorResponse)) {
    return 'Error inesperado.';
  }

  switch (err.status) {
    case 400: {
      const errors = (err.error?.errors ?? {}) as Record<string, string[]>;
      return Object.values(errors).flat().join(' ') || 'Datos no válidos.';
    }
    case 401:
      return 'Inicia sesión de nuevo para ver los datos fiscales.';
    case 403:
      return 'Solo un administrador puede cambiar los datos fiscales.';
    case 0:
      return 'No se ha podido contactar con el servidor.';
    default:
      return 'Error del servidor. Inténtalo de nuevo en unos minutos.';
  }
}
