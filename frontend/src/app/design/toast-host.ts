import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Icon } from './icon';
import { ToastService } from './toast.service';

/** Contenedor de avisos (spec 017, CA-6): región aria-live en la esquina inferior derecha. */
@Component({
  selector: 'app-toast-host',
  imports: [Icon],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="toasts" aria-live="polite" aria-atomic="false">
      @for (toast of toasts.toasts(); track toast.id) {
        <div class="toast" [attr.data-tone]="toast.tone">
          <app-icon [name]="toast.tone === 'success' ? 'check' : 'alert'" [size]="18" />
          <span class="message">{{ toast.message }}</span>
          @if (toast.action; as action) {
            <button type="button" class="sm" (click)="action.run()">{{ action.label }}</button>
          }
          <button
            type="button"
            class="ghost icon-only sm"
            aria-label="Cerrar aviso"
            (click)="toasts.dismiss(toast.id)"
          >
            <app-icon name="close" [size]="16" />
          </button>
        </div>
      }
    </div>
  `,
  styles: `
    .toasts {
      position: fixed;
      right: var(--ff-space-5);
      bottom: var(--ff-space-5);
      z-index: 200;
      display: flex;
      flex-direction: column;
      gap: var(--ff-space-2);
      width: min(380px, calc(100vw - 2 * var(--ff-space-4)));
      pointer-events: none;
    }

    .toast {
      display: flex;
      align-items: center;
      gap: var(--ff-space-3);
      padding: var(--ff-space-2) var(--ff-space-2) var(--ff-space-2) var(--ff-space-4);
      border: 1px solid var(--ff-border);
      border-left: 4px solid var(--ff-success-text);
      border-radius: var(--ff-radius-md);
      background: var(--ff-surface);
      box-shadow: var(--ff-shadow-lg);
      color: var(--ff-text);
      font-size: var(--ff-text-sm);
      font-weight: 500;
      pointer-events: auto;
      animation: ff-toast-in 180ms ease-out;

      > app-icon {
        color: var(--ff-success-text);
      }

      &[data-tone='error'] {
        border-left-color: var(--ff-danger);

        > app-icon {
          color: var(--ff-danger-text);
        }
      }
    }

    .message {
      flex: 1;
    }

    button.icon-only {
      width: 32px;
      min-height: 32px;
    }

    @keyframes ff-toast-in {
      from {
        opacity: 0;
        transform: translateY(8px);
      }
    }

    @media (max-width: 640px) {
      .toasts {
        right: var(--ff-space-4);
        bottom: var(--ff-space-4);
      }
    }
  `,
})
export class ToastHost {
  protected readonly toasts = inject(ToastService);
}
