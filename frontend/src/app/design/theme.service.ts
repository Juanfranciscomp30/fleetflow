import { DestroyRef, inject, Injectable, signal } from '@angular/core';

export const THEME_KEY = 'fleetflow.theme';
export type Theme = 'light' | 'dark';

function isTheme(value: unknown): value is Theme {
  return value === 'light' || value === 'dark';
}

/**
 * Tema claro/oscuro (spec 014, CA-3).
 * Sin preferencia guardada manda el sistema (`prefers-color-scheme`); al elegir uno se fija en
 * `<html data-theme>` y se guarda en localStorage.
 */
@Injectable({ providedIn: 'root' })
export class ThemeService {
  /** Preferencia del usuario; null = la del sistema. */
  private readonly chosen = signal<Theme | null>(readStored());
  private readonly systemDark = signal(prefersDark());

  constructor() {
    this.apply(this.chosen());
    // El CSS sigue al sistema en vivo; el signal también, para que el botón muestre el tema real.
    if (typeof window.matchMedia === 'function') {
      const query = window.matchMedia('(prefers-color-scheme: dark)');
      const onChange = (event: MediaQueryListEvent) => this.systemDark.set(event.matches);
      query.addEventListener?.('change', onChange);
      inject(DestroyRef).onDestroy(() => query.removeEventListener?.('change', onChange));
    }
  }

  /** Tema que se ve ahora mismo. */
  effective(): Theme {
    return this.chosen() ?? (this.systemDark() ? 'dark' : 'light');
  }

  toggle(): void {
    const next: Theme = this.effective() === 'dark' ? 'light' : 'dark';
    this.chosen.set(next);
    try {
      localStorage.setItem(THEME_KEY, next);
    } catch {
      // Sin almacenamiento (modo privado estricto): el tema dura lo que la pestaña.
    }
    this.apply(next);
  }

  private apply(theme: Theme | null): void {
    const root = document.documentElement;
    if (theme) {
      root.dataset['theme'] = theme;
    } else {
      delete root.dataset['theme'];
    }
  }
}

function readStored(): Theme | null {
  try {
    const value = localStorage.getItem(THEME_KEY);
    return isTheme(value) ? value : null;
  } catch {
    return null;
  }
}

function prefersDark(): boolean {
  return (
    typeof window.matchMedia === 'function' &&
    window.matchMedia('(prefers-color-scheme: dark)').matches
  );
}
