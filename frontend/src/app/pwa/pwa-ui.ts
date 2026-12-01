import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Icon } from '../design/icon';
import { PwaService } from './pwa.service';

/** Franja fija cuando no hay conexión (spec 020, CA-7). Se ve también en el login. */
@Component({
  selector: 'app-offline-banner',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (!pwa.online()) {
      <p class="offline-banner" role="status">
        <app-icon name="wifiOff" [size]="18" />Sin conexión. Verás los últimos datos guardados.
      </p>
    }
  `,
  styles: `
    .offline-banner {
      position: sticky;
      top: 0;
      z-index: 150;
      display: flex;
      align-items: center;
      justify-content: center;
      gap: var(--ff-space-2);
      margin: 0;
      padding: var(--ff-space-2) var(--ff-space-4);
      padding-top: max(var(--ff-space-2), env(safe-area-inset-top));
      background: var(--ff-warning-bg);
      color: var(--ff-warning-text);
      font-size: var(--ff-text-sm);
      font-weight: 600;
      text-align: center;
    }
  `,
})
export class OfflineBanner {
  protected readonly pwa = inject(PwaService);
}

/** "Instalar app" en el menú de usuario (spec 020, CA-4 y CA-5). */
@Component({
  selector: 'app-install-button',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.hidden]': '!pwa.canInstall()' },
  template: `
    @if (pwa.canInstall()) {
      <button type="button" class="install" (click)="pwa.install()">
        <app-icon name="install" [size]="18" />Instalar app
      </button>
    }
  `,
  styles: `
    :host {
      grid-column: 1 / -1;
    }

    :host(.hidden) {
      display: none;
    }

    .install {
      justify-content: flex-start;
      width: 100%;
      background: var(--ff-accent);
      color: var(--ff-on-accent);
    }
  `,
})
export class InstallButton {
  protected readonly pwa = inject(PwaService);
}

/**
 * Ayuda para instalar en iPhone (spec 020, CA-5). Va en la raíz de la app y no dentro de la barra lateral,
 * que en el móvil es un cajón desplazado y descolocaría un elemento fijo.
 */
@Component({
  selector: 'app-ios-install-help',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (pwa.iosHelpOpen()) {
      <div class="ios-backdrop" (click)="pwa.closeIosHelp()" aria-hidden="true"></div>
      <div
        class="ios-install-help"
        role="dialog"
        aria-modal="true"
        aria-labelledby="ios-install-title"
      >
        <h2 id="ios-install-title">Instala FleetFlow en tu iPhone</h2>
        <p>
          Pulsa Compartir y luego Añadir a pantalla de inicio.
          <app-icon name="share" [size]="20" />
        </p>
        <button type="button" (click)="pwa.closeIosHelp()">Entendido</button>
      </div>
    }
  `,
  styles: `
    .ios-backdrop {
      position: fixed;
      inset: 0;
      z-index: 300;
      background: rgb(0 0 0 / 45%);
    }

    .ios-install-help {
      position: fixed;
      left: 50%;
      bottom: max(var(--ff-space-5), env(safe-area-inset-bottom));
      z-index: 301;
      width: min(360px, calc(100vw - 2 * var(--ff-space-4)));
      transform: translateX(-50%);
      padding: var(--ff-space-5);
      border-radius: var(--ff-radius-lg);
      background: var(--ff-surface);
      color: var(--ff-text);
      box-shadow: var(--ff-shadow-lg);

      h2 {
        margin: 0 0 var(--ff-space-2);
        font-size: var(--ff-text-lg);
      }

      p {
        display: flex;
        align-items: center;
        gap: var(--ff-space-2);
        margin: 0 0 var(--ff-space-4);
      }

      button {
        width: 100%;
      }
    }
  `,
})
export class IosInstallHelp {
  protected readonly pwa = inject(PwaService);
}
