import { Injectable } from '@angular/core';

/** Respuestas de la API que guarda el service worker para el conductor (spec 020, CA-9). */
@Injectable({ providedIn: 'root' })
export class OfflineDataCache {
  clear(): Promise<void> {
    return Promise.resolve();
  }
}
