import { ChangeDetectionStrategy, Component } from '@angular/core';
import { Icon } from '../design/icon';

/** Panel de marca de login y registro (spec 014, CA-9). */
@Component({
  selector: 'app-brand-panel',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <aside class="brand-panel">
      <div class="brand">
        <svg class="logo" viewBox="0 0 32 32" width="40" height="40" aria-hidden="true">
          <rect width="32" height="32" rx="9" fill="var(--ff-accent)" />
          <path
            d="M9 22V10h10M9 16h7"
            stroke="#1f1300"
            stroke-width="3"
            stroke-linecap="round"
            fill="none"
          />
          <circle cx="22.5" cy="21.5" r="2.5" fill="#1f1300" />
        </svg>
        <span>FleetFlow</span>
      </div>

      <div class="pitch">
        <p class="tagline">Tu flota, tus rutas y tu facturación, en un solo sitio.</p>
        <ul>
          <li><app-icon name="map" />Rutas y viajes con el autocar en el mapa en tiempo real</li>
          <li><app-icon name="alert" />Incidencias de conductores resueltas sin llamadas</li>
          <li><app-icon name="receipt" />Facturación mensual automática con PDF por correo</li>
          <li><app-icon name="shield" />Cada empresa con sus datos aislados y sus roles</li>
        </ul>
      </div>

      <svg class="road" viewBox="0 0 400 120" preserveAspectRatio="none" aria-hidden="true">
        <path d="M-10 90 C 80 20, 160 120, 250 60 S 380 20, 420 40" />
      </svg>
      <p class="foot">Para pymes de transporte escolar, de trabajadores y discrecional.</p>
    </aside>
  `,
  styles: `
    .brand-panel {
      position: relative;
      display: flex;
      flex-direction: column;
      gap: var(--ff-space-10);
      height: 100%;
      padding: var(--ff-space-10);
      overflow: hidden;
      background:
        radial-gradient(120% 80% at 100% 0%, rgb(245 158 11 / 18%), transparent 55%),
        linear-gradient(160deg, #0b2327 0%, #0f3b3c 55%, #0f766e 140%);
      color: #e6efef;
    }

    .brand {
      display: flex;
      align-items: center;
      gap: var(--ff-space-3);
      font-size: var(--ff-text-xl);
      font-weight: 750;
      letter-spacing: -0.02em;
    }

    .pitch {
      margin-block: auto;
    }

    .tagline {
      max-width: 18ch;
      margin-bottom: var(--ff-space-8);
      color: #fff;
      font-size: clamp(1.75rem, 3vw, 2.5rem);
      font-weight: 700;
      line-height: 1.15;
      letter-spacing: -0.03em;
    }

    ul {
      display: flex;
      flex-direction: column;
      gap: var(--ff-space-4);
      margin: 0;
      padding: 0;
      list-style: none;
    }

    li {
      display: flex;
      gap: var(--ff-space-3);
      align-items: center;
      color: #cfe0e0;

      app-icon {
        display: grid;
        place-items: center;
        width: 36px;
        height: 36px;
        border-radius: var(--ff-radius-md);
        background: rgb(255 255 255 / 8%);
        color: #fbbf24;
      }
    }

    .road {
      position: absolute;
      right: 0;
      bottom: 64px;
      left: 0;
      width: 100%;
      height: 120px;
      opacity: 0.5;

      path {
        fill: none;
        stroke: #fbbf24;
        stroke-width: 2;
        stroke-dasharray: 6 8;
      }
    }

    .foot {
      position: relative;
      color: #93abae;
      font-size: var(--ff-text-sm);
    }

    @media (max-width: 899px) {
      .brand-panel {
        gap: var(--ff-space-4);
        padding: var(--ff-space-6) var(--ff-space-5);
      }

      .tagline {
        max-width: none;
        margin-bottom: 0;
        font-size: var(--ff-text-xl);
      }

      ul,
      .road,
      .foot {
        display: none;
      }
    }
  `,
})
export class BrandPanel {}
