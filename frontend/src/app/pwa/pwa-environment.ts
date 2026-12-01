import { InjectionToken } from '@angular/core';

/** Lo que la PWA necesita del navegador (spec 020). Los tests lo sustituyen. */
export interface PwaEnvironment {
  userAgent: string;
  /** iPadOS se presenta como Mac: se distingue porque tiene pantalla táctil. */
  maxTouchPoints: number;
  /** Abierta como app instalada (Android, escritorio o desde la pantalla de inicio del iPhone). */
  isStandalone(): boolean;
  onLine(): boolean;
  reload(): void;
}

export const PWA_ENVIRONMENT = new InjectionToken<PwaEnvironment>('PWA_ENVIRONMENT', {
  providedIn: 'root',
  factory: (): PwaEnvironment => ({
    userAgent: navigator.userAgent,
    maxTouchPoints: navigator.maxTouchPoints ?? 0,
    isStandalone: () =>
      window.matchMedia?.('(display-mode: standalone)').matches === true ||
      (navigator as Navigator & { standalone?: boolean }).standalone === true,
    onLine: () => navigator.onLine,
    reload: () => location.reload(),
  }),
});
