import { Injectable, signal } from '@angular/core';

/** Instalación y estado de la conexión (spec 020). */
@Injectable({ providedIn: 'root' })
export class PwaService {
  readonly online = signal(true);
  readonly isStandalone = signal(false);
  readonly isIos = signal(false);
  readonly canInstall = signal(false);
  readonly iosHelpOpen = signal(false);

  install(): Promise<void> {
    return Promise.resolve();
  }

  closeIosHelp(): void {
    // Pendiente (spec 020).
  }
}
