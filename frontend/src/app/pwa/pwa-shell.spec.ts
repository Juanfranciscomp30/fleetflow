import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { App } from '../app';
import { fakeSession, storeSession } from '../core/session.fixtures';
import { PWA_ENVIRONMENT, PwaEnvironment } from './pwa-environment';

@Component({ template: '<h1>Pantalla</h1>' })
class Dummy {}

/** Spec 020, CA-4, CA-5 y CA-7 en la estructura de la app. */
describe('App: PWA (spec 020)', () => {
  let fixture: ComponentFixture<App>;
  let page: HTMLElement;

  const IPHONE = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 Version/18.1 Mobile/15E148 Safari/604.1';
  const ANDROID = 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 Chrome/131.0 Mobile Safari/537.36';

  async function render(env: Partial<PwaEnvironment> = {}, withSession = true): Promise<void> {
    localStorage.clear();
    if (withSession) {
      storeSession(fakeSession('Driver'));
    }
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([{ path: 'conductor', component: Dummy }, { path: 'login', component: Dummy }]),
        provideHttpClient(),
        provideHttpClientTesting(),
        {
          provide: PWA_ENVIRONMENT,
          useValue: { userAgent: ANDROID, maxTouchPoints: 5, isStandalone: () => false, onLine: () => true, reload: vi.fn(), ...env },
        },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(App);
    page = fixture.nativeElement as HTMLElement;
    await TestBed.inject(Router).navigateByUrl(withSession ? '/conductor' : '/login');
    await fixture.whenStable();
  }

  const installButton = () =>
    Array.from(page.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Instalar app') as HTMLButtonElement | undefined;
  const offlineBanner = () => page.querySelector<HTMLElement>('.offline-banner');

  it('CA7_sin_conexion_muestra_la_franja_y_desaparece_al_volver', async () => {
    await render();
    expect(offlineBanner()).toBeNull();

    window.dispatchEvent(new Event('offline'));
    await fixture.whenStable();
    expect(offlineBanner()?.textContent?.trim()).toBe('Sin conexión. Verás los últimos datos guardados.');
    expect(offlineBanner()?.getAttribute('role')).toBe('status');

    window.dispatchEvent(new Event('online'));
    await fixture.whenStable();
    expect(offlineBanner()).toBeNull();
  });

  it('CA7_la_franja_tambien_se_ve_en_el_login', async () => {
    await render({ onLine: () => false }, false);
    expect(offlineBanner()).not.toBeNull();
  });

  it('CA4_con_beforeinstallprompt_el_menu_de_usuario_ofrece_Instalar_app', async () => {
    await render();
    expect(installButton()).toBeUndefined();

    const event = new Event('beforeinstallprompt', { cancelable: true }) as Event & { prompt: () => Promise<void>; userChoice: Promise<{ outcome: string }> };
    event.prompt = vi.fn(() => Promise.resolve());
    event.userChoice = Promise.resolve({ outcome: 'accepted' });
    window.dispatchEvent(event);
    await fixture.whenStable();

    expect(page.querySelector('.account')?.contains(installButton()!)).toBe(true);
    installButton()!.click();
    await fixture.whenStable();
    expect(event.prompt).toHaveBeenCalledOnce();
    expect(installButton()).toBeUndefined();
  });

  it('CA5_en_iPhone_Instalar_app_muestra_la_ayuda_de_Compartir', async () => {
    await render({ userAgent: IPHONE });

    installButton()!.click();
    await fixture.whenStable();

    const help = page.querySelector<HTMLElement>('[role="dialog"].ios-install-help');
    expect(help?.textContent).toContain('Pulsa Compartir y luego Añadir a pantalla de inicio');
    expect(help?.querySelector('app-icon[name="share"]')).not.toBeNull();

    Array.from(help!.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Entendido')!.click();
    await fixture.whenStable();
    expect(page.querySelector('.ios-install-help')).toBeNull();
  });

  it('CA5_abierta_desde_la_pantalla_de_inicio_no_ofrece_instalar', async () => {
    await render({ userAgent: IPHONE, isStandalone: () => true });
    expect(installButton()).toBeUndefined();
  });
});
