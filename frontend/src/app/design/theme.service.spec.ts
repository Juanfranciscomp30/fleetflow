import { TestBed } from '@angular/core/testing';
import { THEME_KEY, ThemeService } from './theme.service';

/** Spec 014, CA-3: tema claro/oscuro que sigue al sistema hasta que el usuario elige. */
describe('ThemeService (spec 014)', () => {
  const html = document.documentElement;

  function create(systemDark = false): ThemeService {
    window.matchMedia = vi.fn((query: string) => ({
      matches: systemDark && query.includes('dark'),
      media: query,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
    })) as unknown as typeof window.matchMedia;
    TestBed.resetTestingModule();
    return TestBed.inject(ThemeService);
  }

  beforeEach(() => {
    localStorage.clear();
    delete html.dataset['theme'];
  });

  it('CA3_sin preferencia guardada no fuerza tema y manda el sistema', () => {
    const service = create(true);

    expect(html.dataset['theme']).toBeUndefined();
    expect(service.effective()).toBe('dark');
  });

  it('CA3_el botón cambia al tema contrario del efectivo y lo guarda', () => {
    const service = create(false);

    service.toggle();
    expect(html.dataset['theme']).toBe('dark');
    expect(localStorage.getItem(THEME_KEY)).toBe('dark');

    service.toggle();
    expect(html.dataset['theme']).toBe('light');
    expect(localStorage.getItem(THEME_KEY)).toBe('light');
  });

  it('CA3_al arrancar aplica el tema guardado', () => {
    localStorage.setItem(THEME_KEY, 'dark');

    const service = create(false);

    expect(html.dataset['theme']).toBe('dark');
    expect(service.effective()).toBe('dark');
  });

  it('CA3_ignora un valor guardado que no es un tema', () => {
    localStorage.setItem(THEME_KEY, 'rosa');

    create(false);

    expect(html.dataset['theme']).toBeUndefined();
  });
});
