import { Injectable } from '@angular/core';

export const THEME_KEY = 'fleetflow.theme';
export type Theme = 'light' | 'dark';

@Injectable({ providedIn: 'root' })
export class ThemeService {
  effective(): Theme {
    throw new Error('Sin implementar');
  }

  toggle(): void {
    throw new Error('Sin implementar');
  }
}
