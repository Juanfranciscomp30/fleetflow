import { Injectable, signal } from '@angular/core';

export type ToastTone = 'success' | 'error';

export interface Toast {
  id: number;
  message: string;
  tone: ToastTone;
  /** Botón del aviso (spec 020). */
  action?: { label: string; run: () => void };
}

/** Milisegundos que se ve un aviso antes de cerrarse solo (spec 017, CA-6). */
export const TOAST_MS = 4000;

/** Avisos breves de confirmación o error (spec 017). Los pinta `ToastHost` en la estructura de la app. */
@Injectable({ providedIn: 'root' })
export class ToastService {
  private readonly items = signal<Toast[]>([]);
  private next = 1;

  readonly toasts = this.items.asReadonly();

  success(message: string): void {
    this.show(message, 'success');
  }

  error(message: string): void {
    this.show(message, 'error');
  }

  /** Aviso con un botón que no se cierra solo (spec 020: "Hay una versión nueva" con "Actualizar"). */
  action(message: string, action: { label: string; run: () => void }): void {
    this.show(message, 'success', action);
  }

  dismiss(id: number): void {
    this.items.update((list) => list.filter((toast) => toast.id !== id));
  }

  private show(message: string, tone: ToastTone, action?: Toast['action']): void {
    const toast: Toast = { id: this.next++, message, tone, ...(action ? { action } : {}) };
    // Como mucho tres a la vez: el más antiguo deja sitio, salvo los que tienen botón (no se pueden volver a mostrar).
    this.items.update((list) => {
      const kept = [...list];
      while (kept.length > 2) {
        const oldestPlain = kept.findIndex((t) => !t.action);
        if (oldestPlain === -1) {
          break;
        }
        kept.splice(oldestPlain, 1);
      }
      return [...kept, toast];
    });
    if (!action) {
      setTimeout(() => this.dismiss(toast.id), TOAST_MS);
    }
  }
}
