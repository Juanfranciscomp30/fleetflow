import { inject, Injectable } from '@angular/core';
import { SwUpdate } from '@angular/service-worker';
import { filter } from 'rxjs';
import { ToastService } from '../design/toast.service';
import { PWA_ENVIRONMENT } from './pwa-environment';

/** Avisa de versiones nuevas del service worker (spec 020, CA-6). Sin service worker (desarrollo, tests), no hace nada. */
@Injectable({ providedIn: 'root' })
export class PwaUpdates {
  private readonly updates = inject(SwUpdate);
  private readonly toasts = inject(ToastService);
  private readonly env = inject(PWA_ENVIRONMENT);
  private started = false;

  start(): void {
    if (this.started || !this.updates.isEnabled) {
      return;
    }
    this.started = true;

    this.updates.versionUpdates
      .pipe(filter((event) => event.type === 'VERSION_READY'))
      .subscribe(() =>
        this.toasts.action('Hay una versión nueva de FleetFlow', {
          label: 'Actualizar',
          run: () => this.env.reload(),
        }),
      );
    // La caché del service worker se ha perdido a medias: la única salida segura es recargar.
    this.updates.unrecoverable.subscribe(() => this.env.reload());
  }
}
