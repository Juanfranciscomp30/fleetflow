import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { fakeSession, storeSession } from '../core/session.fixtures';
import { OfflineDataCache } from './offline-data-cache';

@Component({ template: '' })
class Login {}

/** Spec 020, CA-9: los datos guardados del conductor se borran al cerrar sesión. */
describe('OfflineDataCache (spec 020, CA-9)', () => {
  let stores: Record<string, Map<string, unknown>>;
  let deleteCache: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    stores = {
      'ngsw:/:db:1:data:driver:cache': new Map([['/api/routes/mine', {}], ['/api/routes/r1/trips/current', {}]]),
      'ngsw:/:db:1:data:driver:lru': new Map([['lru', {}]]),
      'ngsw:/:1:assets:app:cache': new Map([['/index.html', {}]]),
    };
    deleteCache = vi.fn();
    const cacheFor = (name: string) => ({
      keys: () => Promise.resolve([...stores[name].keys()].map((url) => ({ url }))),
      delete: (request: { url: string }) => Promise.resolve(stores[name].delete(request.url)),
    });
    vi.stubGlobal('caches', {
      keys: () => Promise.resolve(Object.keys(stores)),
      open: (name: string) => Promise.resolve(cacheFor(name)),
      delete: deleteCache,
    });
  });

  afterEach(() => vi.unstubAllGlobals());

  it('CA9_borra_las_respuestas_guardadas_del_conductor_y_deja_la_app_shell', async () => {
    await TestBed.inject(OfflineDataCache).clear();

    expect(stores['ngsw:/:db:1:data:driver:cache'].size).toBe(0);
    expect(stores['ngsw:/:1:assets:app:cache'].size).toBe(1);
    // Se vacían en lugar de borrarse: el service worker sigue usando la misma caché abierta.
    expect(deleteCache).not.toHaveBeenCalled();
  });

  it('CA9_sin_Cache_Storage_no_falla', async () => {
    vi.stubGlobal('caches', undefined);
    await expect(TestBed.inject(OfflineDataCache).clear()).resolves.toBeUndefined();
  });

  it('CA9_al_cerrar_sesion_se_borran_los_datos_guardados', () => {
    localStorage.clear();
    storeSession(fakeSession('Driver'));
    const clear = vi.fn(() => Promise.resolve());
    TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: 'login', component: Login }]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: OfflineDataCache, useValue: { clear } },
      ],
    });

    TestBed.inject(AuthService).logout();

    expect(clear).toHaveBeenCalled();
  });
});

describe('AuthService y datos guardados (spec 020, CA-9)', () => {
  it('CA9_al_arrancar_con_una_sesion_caducada_tambien_se_borran', () => {
    localStorage.clear();
    storeSession(fakeSession('Driver', -1000));
    const clear = vi.fn(() => Promise.resolve());
    TestBed.configureTestingModule({
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), { provide: OfflineDataCache, useValue: { clear } }],
    });

    TestBed.inject(AuthService);

    expect(clear).toHaveBeenCalled();
  });
});
