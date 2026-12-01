import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { PWA_ENVIRONMENT } from './pwa-environment';

/** Evento `beforeinstallprompt` de Chrome y Edge (no está en los tipos de TypeScript). */
interface InstallPromptEvent extends Event {
  prompt(): Promise<void>;
  userChoice: Promise<{ outcome: 'accepted' | 'dismissed' | string }>;
}

declare global {
  interface Window {
    /** Aviso de instalación capturado en index.html antes de que arranque Angular (spec 020). */
    __ffInstallPrompt?: Event;
  }
}

/**
 * Instalación de la app y estado de la conexión (spec 020, CA-4, CA-5 y CA-7).
 * Android y escritorio: se guarda `beforeinstallprompt` y "Instalar app" abre el diálogo del navegador.
 * iPhone y iPad: Safari no lo tiene, así que "Instalar app" explica cómo añadirla a la pantalla de inicio.
 */
@Injectable({ providedIn: 'root' })
export class PwaService {
  private readonly env = inject(PWA_ENVIRONMENT);
  private readonly prompt = signal<InstallPromptEvent | null>(null);
  private readonly installed = signal(false);
  private readonly onlineState = signal(this.env.onLine());

  readonly online = this.onlineState.asReadonly();
  readonly isStandalone = signal(this.env.isStandalone()).asReadonly();
  readonly isIos = signal(detectIos(this.env.userAgent, this.env.maxTouchPoints)).asReadonly();
  readonly canInstall = computed(
    () => !this.isStandalone() && !this.installed() && (this.prompt() !== null || this.isIos()),
  );
  private readonly helpOpen = signal(false);
  readonly iosHelpOpen = this.helpOpen.asReadonly();

  constructor() {
    const early = window.__ffInstallPrompt;
    if (early) {
      this.prompt.set(early as InstallPromptEvent);
    }

    const onPrompt = (event: Event) => {
      // Sin preventDefault, Chrome muestra su propio aviso; así se ofrece solo desde el menú.
      event.preventDefault();
      this.prompt.set(event as InstallPromptEvent);
    };
    const onInstalled = () => {
      this.installed.set(true);
      this.prompt.set(null);
    };
    const onOnline = () => this.onlineState.set(true);
    const onOffline = () => this.onlineState.set(false);
    window.addEventListener('beforeinstallprompt', onPrompt);
    window.addEventListener('appinstalled', onInstalled);
    window.addEventListener('online', onOnline);
    window.addEventListener('offline', onOffline);
    inject(DestroyRef).onDestroy(() => {
      window.removeEventListener('beforeinstallprompt', onPrompt);
      window.removeEventListener('appinstalled', onInstalled);
      window.removeEventListener('online', onOnline);
      window.removeEventListener('offline', onOffline);
    });
  }

  async install(): Promise<void> {
    const prompt = this.prompt();
    if (prompt) {
      // El navegador solo deja usar cada aviso una vez, lo acepte o no.
      this.prompt.set(null);
      window.__ffInstallPrompt = undefined;
      await prompt.prompt();
      const choice = await prompt.userChoice;
      if (choice.outcome === 'accepted') {
        this.installed.set(true);
      }
      return;
    }

    if (this.isIos()) {
      this.helpOpen.set(true);
    }
  }

  closeIosHelp(): void {
    this.helpOpen.set(false);
  }
}

function detectIos(userAgent: string, maxTouchPoints: number): boolean {
  return /iPhone|iPad|iPod/.test(userAgent) || (/Macintosh/.test(userAgent) && maxTouchPoints > 1);
}
