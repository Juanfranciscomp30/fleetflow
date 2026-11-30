import { Type } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { AuthService } from '../core/auth.service';
import { LoginPage } from './login/login-page';
import { RegisterPage } from './register/register-page';

/** Spec 014, CA-9: login y registro con el panel de marca. */
describe('Panel de marca en login y registro (spec 014)', () => {
  async function render(component: Type<unknown>): Promise<HTMLElement> {
    await TestBed.configureTestingModule({
      imports: [component],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: {} },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap({}) } } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(component);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  for (const [name, component] of [['login', LoginPage], ['registro', RegisterPage]] as [string, Type<unknown>][]) {
    it(`CA9_${name} muestra el panel de marca con lema y ventajas junto al formulario`, async () => {
      const page = await render(component);

      const panel = page.querySelector('.brand-panel');
      expect(panel?.textContent).toContain('FleetFlow');
      expect(panel?.querySelector('.tagline')?.textContent?.trim().length).toBeGreaterThan(0);
      expect(panel?.querySelectorAll('li').length).toBeGreaterThanOrEqual(3);
      expect(page.querySelector('form')).not.toBeNull();
    });
  }
});
