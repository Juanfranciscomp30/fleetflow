import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { provideRouter } from '@angular/router';
import { routes } from '../app.routes';
import { fakeSession, storeSession } from './session.fixtures';

@Component({ template: 'stub' })
class Stub {}

/** Rutas reales de la app con las pantallas sustituidas por un componente vacío. */
const stubbedRoutes = routes.map((r) => (r.loadComponent ? { ...r, loadComponent: undefined, component: Stub } : r));

describe('Guards de sesión (spec 012)', () => {
  async function open(url: string): Promise<string> {
    TestBed.configureTestingModule({
      providers: [provideRouter(stubbedRoutes), provideHttpClient(), provideHttpClientTesting()],
    });
    const harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    return TestBed.inject(Router).url;
  }

  beforeEach(() => localStorage.clear());

  it('CA1_sin sesión, /flota lleva a /login con returnUrl', async () => {
    expect(await open('/flota')).toBe('/login?returnUrl=%2Fflota');
  });

  it('CA1_sin sesión, la raíz lleva a /login', async () => {
    expect(await open('/')).toBe('/login');
  });

  it('CA1_con sesión de Office, /flota se abre', async () => {
    storeSession(fakeSession('Office'));
    expect(await open('/flota')).toBe('/flota');
  });

  it('CA8_con la sesión caducada, /flota lleva a /login', async () => {
    storeSession(fakeSession('Office', -1));
    expect(await open('/flota')).toBe('/login?returnUrl=%2Fflota');
  });

  it('CA12_un Driver que abre /flota o /facturas acaba en /incidencias', async () => {
    storeSession(fakeSession('Driver'));
    expect(await open('/flota')).toBe('/incidencias');
  });

  it('CA12_un Driver no puede abrir /facturas', async () => {
    storeSession(fakeSession('Driver'));
    expect(await open('/facturas')).toBe('/incidencias');
  });

  // Spec 015, CA-7: la pantalla Mi ruta es solo del conductor.
  it('CA7_Mi ruta es solo del Driver: Office que abre /conductor acaba en /flota', async () => {
    storeSession(fakeSession('Office'));
    expect(await open('/conductor')).toBe('/flota');
  });

  // Spec 016, CA-7: la pantalla Rutas es de Admin y Office.
  it('CA7_Rutas es de Office: abre /rutas/nueva', async () => {
    storeSession(fakeSession('Office'));
    expect(await open('/rutas/nueva')).toBe('/rutas/nueva');
  });

  it('CA7_Rutas no es del Driver: un conductor que abre /rutas acaba en su inicio', async () => {
    storeSession(fakeSession('Driver'));
    expect(await open('/rutas')).toBe('/incidencias');
  });

  it('CA16_con sesión, /login y /registro llevan a la página de inicio', async () => {
    storeSession(fakeSession('Admin'));
    expect(await open('/login')).toBe('/flota');
  });

  it('CA16_con sesión de Driver, /registro lleva a /incidencias', async () => {
    storeSession(fakeSession('Driver'));
    expect(await open('/registro')).toBe('/incidencias');
  });

  it('con sesión, la raíz lleva a la página de inicio del rol', async () => {
    storeSession(fakeSession('Driver'));
    expect(await open('/')).toBe('/incidencias');
  });
});
