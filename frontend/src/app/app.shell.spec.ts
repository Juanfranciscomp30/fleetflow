import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { App } from './app';
import { Role } from './core/session';
import { fakeSession, storeSession } from './core/session.fixtures';

@Component({ template: '<h1>Pantalla</h1>' })
class Dummy {}

/** Spec 014, CA-4 y CA-5: barra lateral, cabecera y menú en móvil. */
describe('App: estructura (spec 014)', () => {
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  async function render(role?: Role, url = '/flota'): Promise<void> {
    localStorage.clear();
    if (role) {
      storeSession(fakeSession(role));
    }

    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([
          { path: 'flota', component: Dummy },
          { path: 'incidencias', component: Dummy },
          { path: 'facturas', component: Dummy },
        ]),
        provideHttpClient(),
        provideHttpClientTesting(),
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(App);
    page = fixture.nativeElement as HTMLElement;
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
  }

  const sidebar = () => page.querySelector<HTMLElement>('.sidebar');
  const header = () => page.querySelector<HTMLElement>('.app-header');
  const menuButton = () => page.querySelector<HTMLButtonElement>('button[aria-label="Abrir menú"]');

  it('CA4_con sesión hay barra lateral con el menú y el usuario, y cabecera con título y botón de tema', async () => {
    await render('Office', '/incidencias');

    expect(sidebar()).not.toBeNull();
    expect(sidebar()!.textContent).toContain('Ana Pérez');
    expect(sidebar()!.textContent).toContain('Oficina');
    expect(header()!.querySelector('.crumb-current')?.textContent?.trim()).toBe('Incidencias');
    expect(header()!.querySelector('button[aria-label^="Cambiar a modo"]')).not.toBeNull();
  });

  it('CA4_el enlace de la pantalla actual lleva aria-current="page"', async () => {
    await render('Admin', '/facturas');

    const current = Array.from(page.querySelectorAll('nav a[aria-current="page"]')).map((a) => a.textContent?.trim());
    expect(current).toEqual(['Facturas']);
  });

  it('CA4_hay un enlace "Saltar al contenido" que apunta al main', async () => {
    await render('Admin');

    const skip = page.querySelector<HTMLAnchorElement>('a.skip-link');
    expect(skip?.textContent?.trim()).toBe('Saltar al contenido');
    expect(skip?.getAttribute('href')).toBe('#contenido');
    expect(page.querySelector('main#contenido')).not.toBeNull();
  });

  it('CA4_sin sesión no hay barra lateral ni cabecera', async () => {
    await render(undefined, '/flota');

    expect(sidebar()).toBeNull();
    expect(header()).toBeNull();
    expect(page.querySelector('main#contenido')).not.toBeNull();
  });

  it('CA5_el botón de menú abre la barra lateral y elegir una opción la cierra', async () => {
    await render('Admin');

    expect(menuButton()!.getAttribute('aria-expanded')).toBe('false');
    menuButton()!.click();
    await fixture.whenStable();
    expect(menuButton()!.getAttribute('aria-expanded')).toBe('true');
    expect(sidebar()!.classList).toContain('open');

    Array.from(page.querySelectorAll<HTMLAnchorElement>('nav a')).find((a) => a.textContent?.trim() === 'Incidencias')!.click();
    await fixture.whenStable();
    expect(sidebar()!.classList).not.toContain('open');
    expect(menuButton()!.getAttribute('aria-expanded')).toBe('false');
  });
});
