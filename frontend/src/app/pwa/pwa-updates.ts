import { Injectable } from '@angular/core';

/** Avisa de versiones nuevas del service worker (spec 020, CA-6). */
@Injectable({ providedIn: 'root' })
export class PwaUpdates {
  start(): void {
    // Pendiente (spec 020).
  }
}
