import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { App } from './app';
import { SESSION_KEY } from './core/session';
import { fakeSession, storeSession } from './core/session.fixtures';
import { Role } from './core/session';

describe('App (spec 012)', () => {
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  async function render(role?: Role): Promise<void> {
    localStorage.clear();
    if (role) {
      storeSession(fakeSession(role));
    }

    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    fixture = TestBed.createComponent(App);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  }

  const links = () =>
    Array.from(page.querySelectorAll('nav a[href]')).map((a) => a.textContent?.trim());
  const logoutButton = () =>
    Array.from(page.querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === 'Cerrar sesión',
    );

  it('CA11_Admin ve Inicio, Flota, Rutas, Mapa en vivo, Incidencias, Facturas, Clientes y Datos fiscales', async () => {
    await render('Admin');
    expect(links()).toEqual([
      'Inicio',
      'Flota',
      'Rutas',
      'Mapa en vivo',
      'Incidencias',
      'Facturas',
      'Clientes',
      'Datos fiscales',
    ]);
  });

  it('CA11_Office ve Inicio, Flota, Rutas, Mapa en vivo, Incidencias, Facturas, Clientes y Datos fiscales', async () => {
    await render('Office');
    expect(links()).toEqual([
      'Inicio',
      'Flota',
      'Rutas',
      'Mapa en vivo',
      'Incidencias',
      'Facturas',
      'Clientes',
      'Datos fiscales',
    ]);
  });

  it('CA11_Driver ve Mi ruta e Incidencias, con su nombre, empresa y rol en español', async () => {
    await render('Driver');

    expect(links()).toEqual(['Mi ruta', 'Incidencias']);
    const text = page.querySelector('nav')?.textContent ?? '';
    expect(text).toContain('Ana Pérez');
    expect(text).toContain('Autocares Acme');
    expect(text).toContain('Conductor');
  });

  it('CA13_sin sesión no hay enlaces ni botón de cerrar sesión', async () => {
    await render();

    expect(links()).toEqual([]);
    expect(logoutButton()).toBeUndefined();
  });

  it('CA10_"Cerrar sesión" borra la sesión y lleva a /login', async () => {
    await render('Office');
    const navigate = vi.fn((_url: unknown) => Promise.resolve(true));
    TestBed.inject(Router).navigateByUrl = navigate as unknown as Router['navigateByUrl'];

    logoutButton()!.click();
    await fixture.whenStable();

    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
    expect(String(navigate.mock.calls.at(-1)?.[0])).toBe('/login');
    expect(links()).toEqual([]);
  });
});
