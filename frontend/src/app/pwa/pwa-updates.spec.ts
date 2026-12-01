import { TestBed } from '@angular/core/testing';
import { SwUpdate, UnrecoverableStateEvent, VersionEvent } from '@angular/service-worker';
import { Subject } from 'rxjs';
import { ToastService } from '../design/toast.service';
import { PWA_ENVIRONMENT } from './pwa-environment';
import { PwaUpdates } from './pwa-updates';

/** Spec 020, CA-6: aviso de versión nueva. */
describe('PwaUpdates (spec 020, CA-6)', () => {
  let versionUpdates: Subject<VersionEvent>;
  let unrecoverable: Subject<UnrecoverableStateEvent>;
  let reload: ReturnType<typeof vi.fn>;
  let toasts: ToastService;

  function start(isEnabled = true): void {
    versionUpdates = new Subject();
    unrecoverable = new Subject();
    reload = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        { provide: SwUpdate, useValue: { isEnabled, versionUpdates, unrecoverable } },
        {
          provide: PWA_ENVIRONMENT,
          useValue: { userAgent: '', maxTouchPoints: 0, isStandalone: () => false, onLine: () => true, reload },
        },
      ],
    });
    toasts = TestBed.inject(ToastService);
    TestBed.inject(PwaUpdates).start();
  }

  const ready = (): VersionEvent => ({
    type: 'VERSION_READY',
    currentVersion: { hash: 'a' },
    latestVersion: { hash: 'b' },
  });

  it('CA6_con_una_version_nueva_lista_avisa_con_el_boton_Actualizar_que_recarga', () => {
    start();

    versionUpdates.next(ready());

    const toast = toasts.toasts().at(-1)!;
    expect(toast.message).toBe('Hay una versión nueva de FleetFlow');
    expect(toast.action?.label).toBe('Actualizar');
    toast.action!.run();
    expect(reload).toHaveBeenCalledOnce();
  });

  it('CA6_el_aviso_de_version_nueva_no_se_cierra_solo', () => {
    vi.useFakeTimers();
    try {
      start();
      versionUpdates.next(ready());
      vi.advanceTimersByTime(60_000);
      expect(toasts.toasts().some((t) => t.message === 'Hay una versión nueva de FleetFlow')).toBe(true);
    } finally {
      vi.useRealTimers();
    }
  });

  it('CA6_otros_eventos_de_version_no_avisan', () => {
    start();

    versionUpdates.next({ type: 'VERSION_DETECTED', version: { hash: 'b' } });

    expect(toasts.toasts()).toEqual([]);
  });

  it('CA6_si_el_service_worker_queda_irrecuperable_recarga_sin_preguntar', () => {
    start();

    unrecoverable.next({ type: 'UNRECOVERABLE_STATE', reason: 'cache borrada' });

    expect(reload).toHaveBeenCalledOnce();
  });

  it('CA2_sin_service_worker_no_hace_nada', () => {
    start(false);
    versionUpdates.next(ready());
    expect(toasts.toasts()).toEqual([]);
  });
});

describe('ToastService: avisos con botón (spec 020, CA-6)', () => {
  it('CA6_el_aviso_de_version_nueva_no_lo_desplazan_otros_avisos', () => {
    const toasts = TestBed.inject(ToastService);
    toasts.action('Hay una versión nueva de FleetFlow', { label: 'Actualizar', run: () => undefined });

    for (let i = 0; i < 5; i++) {
      toasts.success(`Guardado ${i}`);
    }

    expect(toasts.toasts().some((t) => t.action)).toBe(true);
    expect(toasts.toasts().length).toBe(3);
    expect(toasts.toasts().at(-1)?.message).toBe('Guardado 4');
  });
});
