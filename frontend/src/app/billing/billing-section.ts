import { Component } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';

/** Sección Facturas con pestañas Facturas / Presupuestos (spec 024, CA-9). */
@Component({
  selector: 'app-billing-section',
  imports: [RouterLink, RouterLinkActive, RouterOutlet],
  template: `
    <nav class="billing-tabs" aria-label="Facturación">
      <a
        routerLink="/facturas"
        routerLinkActive="active"
        [routerLinkActiveOptions]="{ exact: true }"
        ariaCurrentWhenActive="page"
        >Facturas</a
      >
      <a routerLink="/facturas/presupuestos" routerLinkActive="active" ariaCurrentWhenActive="page"
        >Presupuestos</a
      >
    </nav>
    <router-outlet />
  `,
  styles: `
    .billing-tabs {
      display: flex;
      gap: var(--ff-space-2);
      max-width: var(--ff-content-max);
      margin: var(--ff-space-6) auto calc(-1 * var(--ff-space-4));
      padding: 0 var(--ff-space-6);
      border-bottom: 1px solid var(--ff-border);

      a {
        padding: var(--ff-space-2) var(--ff-space-4);
        border-bottom: 2px solid transparent;
        color: var(--ff-text-muted);
        font-weight: 600;
        text-decoration: none;

        &.active {
          border-bottom-color: var(--ff-accent);
          color: inherit;
        }
      }
    }
  `,
})
export class BillingSection {}
