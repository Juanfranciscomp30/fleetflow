import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { routes } from '../app.routes';
import { BillingSection } from './billing-section';

/** Spec 024, CA-9: la sección Facturas tiene una pestaña Presupuestos. */
describe('Sección Facturas con pestañas (spec 024)', () => {
  it('CA9_/facturas/presupuestos está protegida para Admin y Office', () => {
    const billing = routes.find((r) => r.path === 'facturas');

    expect(billing?.canActivate?.length).toBe(1);
    expect(billing?.data?.['roles']).toEqual(['Admin', 'Office']);
    expect(billing?.children?.map((c) => c.path)).toEqual(['', 'presupuestos']);
  });

  it('CA9_muestra las pestañas Facturas y Presupuestos', async () => {
    await TestBed.configureTestingModule({
      imports: [BillingSection],
      providers: [provideRouter([])],
    }).compileComponents();
    const fixture = TestBed.createComponent(BillingSection);
    await fixture.whenStable();

    const tabs = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('nav a')).map((a) => [
      a.textContent?.trim(),
      a.getAttribute('href'),
    ]);
    expect(tabs).toEqual([
      ['Facturas', '/facturas'],
      ['Presupuestos', '/facturas/presupuestos'],
    ]);
  });
});
