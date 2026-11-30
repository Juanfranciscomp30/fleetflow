import { TestBed } from '@angular/core/testing';
import { ToastHost } from './toast-host';
import { ToastService } from './toast.service';

/** Spec 017, CA-6: avisos accesibles que se cierran solos o con su botón. */
describe('Avisos (spec 017)', () => {
  beforeEach(() => vi.useFakeTimers());
  afterEach(() => vi.useRealTimers());

  async function render() {
    await TestBed.configureTestingModule({ imports: [ToastHost] }).compileComponents();
    const fixture = TestBed.createComponent(ToastHost);
    fixture.detectChanges();
    return { fixture, page: fixture.nativeElement as HTMLElement, toasts: TestBed.inject(ToastService) };
  }

  it('CA6_el aviso aparece en una región aria-live', async () => {
    const { fixture, page, toasts } = await render();

    toasts.success('Vehículo dado de alta');
    fixture.detectChanges();

    expect(page.querySelector('[aria-live="polite"]')?.textContent).toContain('Vehículo dado de alta');
  });

  it('CA6_se cierra con su botón', async () => {
    const { fixture, page, toasts } = await render();
    toasts.success('Guardado');
    fixture.detectChanges();

    page.querySelector<HTMLButtonElement>('button[aria-label="Cerrar aviso"]')!.click();
    fixture.detectChanges();

    expect(page.textContent).not.toContain('Guardado');
  });

  it('CA6_desaparece solo a los 4 segundos', async () => {
    const { fixture, page, toasts } = await render();
    toasts.success('Guardado');
    fixture.detectChanges();

    vi.advanceTimersByTime(3900);
    fixture.detectChanges();
    expect(page.textContent).toContain('Guardado');

    vi.advanceTimersByTime(200);
    fixture.detectChanges();
    expect(page.textContent).not.toContain('Guardado');
  });
});
