import { TestBed } from '@angular/core/testing';
import { PWA_ENVIRONMENT, PwaEnvironment } from './pwa-environment';
import { PwaService } from './pwa.service';

/** Spec 020, CA-4, CA-5 y CA-7: instalación, iPhone y estado de la conexión. */
describe('PwaService (spec 020)', () => {
  let env: PwaEnvironment & { standalone: boolean; online: boolean };

  const ANDROID = 'Mozilla/5.0 (Linux; Android 14; Pixel 8) AppleWebKit/537.36 Chrome/131.0 Mobile Safari/537.36';
  const IPHONE = 'Mozilla/5.0 (iPhone; CPU iPhone OS 18_1 like Mac OS X) AppleWebKit/605.1.15 Version/18.1 Mobile/15E148 Safari/604.1';

  function create(userAgent = ANDROID, maxTouchPoints = 5, standalone = false): PwaService {
    env = {
      userAgent,
      maxTouchPoints,
      standalone,
      online: true,
      isStandalone: () => env.standalone,
      onLine: () => env.online,
      reload: vi.fn(),
    };
    TestBed.configureTestingModule({ providers: [{ provide: PWA_ENVIRONMENT, useValue: env }] });
    return TestBed.inject(PwaService);
  }

  function installPrompt(outcome: 'accepted' | 'dismissed') {
    const event = new Event('beforeinstallprompt', { cancelable: true }) as Event & {
      prompt: ReturnType<typeof vi.fn>;
      userChoice: Promise<{ outcome: string }>;
    };
    event.prompt = vi.fn(() => Promise.resolve());
    event.userChoice = Promise.resolve({ outcome });
    return event;
  }

  afterEach(() => TestBed.resetTestingModule());

  it('CA4_sin_beforeinstallprompt_en_Android_no_ofrece_instalar', () => {
    const pwa = create();
    expect(pwa.canInstall()).toBe(false);
  });

  it('CA4_con_beforeinstallprompt_ofrece_instalar_y_abre_el_dialogo_del_navegador', async () => {
    const pwa = create();
    const event = installPrompt('accepted');
    window.dispatchEvent(event);

    expect(event.defaultPrevented).toBe(true);
    expect(pwa.canInstall()).toBe(true);

    await pwa.install();

    expect(event.prompt).toHaveBeenCalledOnce();
    expect(pwa.canInstall()).toBe(false);
  });

  it('CA4_si_rechaza_la_instalacion_el_navegador_no_deja_volver_a_usar_el_mismo_aviso', async () => {
    const pwa = create();
    window.dispatchEvent(installPrompt('dismissed'));

    await pwa.install();

    expect(pwa.canInstall()).toBe(false);
  });

  it('CA4_tras_appinstalled_desaparece_el_boton', () => {
    const pwa = create();
    window.dispatchEvent(installPrompt('accepted'));

    window.dispatchEvent(new Event('appinstalled'));

    expect(pwa.canInstall()).toBe(false);
  });

  it('CA4_abierta_como_app_instalada_no_ofrece_instalar', () => {
    const pwa = create(IPHONE, 5, true);
    window.dispatchEvent(installPrompt('accepted'));

    expect(pwa.isStandalone()).toBe(true);
    expect(pwa.canInstall()).toBe(false);
  });

  it('CA4_usa_el_aviso_de_instalacion_que_llego_antes_de_arrancar_Angular', () => {
    const early = installPrompt('accepted');
    (window as { __ffInstallPrompt?: Event }).__ffInstallPrompt = early;

    const pwa = create();

    expect(pwa.canInstall()).toBe(true);
    delete (window as { __ffInstallPrompt?: Event }).__ffInstallPrompt;
  });

  it('CA5_en_iPhone_ofrece_instalar_y_muestra_la_ayuda_de_Compartir', async () => {
    const pwa = create(IPHONE);

    expect(pwa.isIos()).toBe(true);
    expect(pwa.canInstall()).toBe(true);

    await pwa.install();

    expect(pwa.iosHelpOpen()).toBe(true);
    pwa.closeIosHelp();
    expect(pwa.iosHelpOpen()).toBe(false);
  });

  it('CA5_un_iPad_que_se_presenta_como_Mac_tambien_es_iOS', () => {
    const pwa = create('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/18.1 Safari/605.1.15', 5);
    expect(pwa.isIos()).toBe(true);
  });

  it('CA5_un_Mac_de_verdad_no_es_iOS', () => {
    const pwa = create('Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 Version/18.1 Safari/605.1.15', 0);
    expect(pwa.isIos()).toBe(false);
  });

  it('CA7_sigue_los_eventos_online_y_offline', () => {
    const pwa = create();
    expect(pwa.online()).toBe(true);

    window.dispatchEvent(new Event('offline'));
    expect(pwa.online()).toBe(false);

    window.dispatchEvent(new Event('online'));
    expect(pwa.online()).toBe(true);
  });

  it('CA7_arranca_sin_conexion_si_el_navegador_ya_esta_offline', () => {
    TestBed.configureTestingModule({
      providers: [
        {
          provide: PWA_ENVIRONMENT,
          useValue: { userAgent: ANDROID, maxTouchPoints: 5, isStandalone: () => false, onLine: () => false, reload: vi.fn() },
        },
      ],
    });
    expect(TestBed.inject(PwaService).online()).toBe(false);
  });
});
