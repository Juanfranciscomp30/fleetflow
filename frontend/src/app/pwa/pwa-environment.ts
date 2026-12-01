import { InjectionToken } from '@angular/core';

/** Lo que la PWA necesita del navegador (spec 020). Los tests lo sustituyen. */
export interface PwaEnvironment {
  userAgent: string;
  maxTouchPoints: number;
  isStandalone(): boolean;
  onLine(): boolean;
  reload(): void;
}

export const PWA_ENVIRONMENT = new InjectionToken<PwaEnvironment>('PWA_ENVIRONMENT', {
  providedIn: 'root',
  factory: () => {
    throw new Error('Pendiente (spec 020)');
  },
});
