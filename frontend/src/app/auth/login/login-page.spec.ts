import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { fakeSession } from '../../core/session.fixtures';
import { LoginPage } from './login-page';

describe('LoginPage (spec 012)', () => {
  let auth: { login: ReturnType<typeof vi.fn>; homeUrl: ReturnType<typeof vi.fn> };
  let navigate: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<LoginPage>;
  let page: HTMLElement;

  async function render(query: Record<string, string> = {}): Promise<void> {
    auth = {
      login: vi.fn(() => of(fakeSession('Office'))),
      homeUrl: vi.fn(() => '/flota'),
    };

    await TestBed.configureTestingModule({
      imports: [LoginPage],
      providers: [
        provideRouter([]),
        { provide: AuthService, useValue: auth },
        { provide: ActivatedRoute, useValue: { snapshot: { queryParamMap: convertToParamMap(query) } } },
      ],
    }).compileComponents();

    navigate = vi.fn((_url: unknown) => Promise.resolve(true));
    TestBed.inject(Router).navigateByUrl = navigate as unknown as Router['navigateByUrl'];

    fixture = TestBed.createComponent(LoginPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  }

  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  const submit = async () => {
    const button = Array.from(page.querySelectorAll('button')).find((b) => b.textContent?.trim() === 'Entrar');
    button!.click();
    await fixture.whenStable();
  };

  const alert = () => page.querySelector('[role="alert"]')?.textContent?.trim();

  it('CA2_con credenciales correctas entra y va al returnUrl', async () => {
    await render({ returnUrl: '/facturas' });
    type('email', 'ana@acme.es');
    type('password', 'Secreta123');

    await submit();

    expect(auth.login).toHaveBeenCalledWith('ana@acme.es', 'Secreta123');
    expect(navigate).toHaveBeenCalledWith('/facturas');
  });

  it('CA2_sin returnUrl va a la página de inicio del rol', async () => {
    await render();
    type('email', 'ana@acme.es');
    type('password', 'Secreta123');

    await submit();

    expect(navigate).toHaveBeenCalledWith('/flota');
  });

  it('CA3_con credenciales erróneas muestra el error y no navega', async () => {
    await render();
    auth.login.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 401 })));
    type('email', 'ana@acme.es');
    type('password', 'mala');

    await submit();

    expect(alert()).toBe('Email o contraseña incorrectos.');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('CA3_sin conexión con el servidor lo dice', async () => {
    await render();
    auth.login.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 0 })));
    type('email', 'ana@acme.es');
    type('password', 'Secreta123');

    await submit();

    expect(alert()).toBe('No se ha podido contactar con el servidor.');
  });

  it('CA4_con el formulario vacío o un email mal formado no llama a la API', async () => {
    await render();
    await submit();
    type('email', 'no-es-un-email');
    type('password', 'Secreta123');
    await submit();

    expect(auth.login).not.toHaveBeenCalled();
  });

  it('CA5_ignora un returnUrl externo y va a la página de inicio', async () => {
    await render({ returnUrl: '//evil.example' });
    type('email', 'ana@acme.es');
    type('password', 'Secreta123');

    await submit();

    expect(navigate).toHaveBeenCalledWith('/flota');
  });

  it('CA7_muestra el aviso de sesión caducada', async () => {
    await render({ returnUrl: '/flota', expired: '1' });

    expect(page.querySelector('[role="status"]')?.textContent?.trim()).toBe(
      'Tu sesión ha caducado. Vuelve a iniciar sesión.',
    );
  });

  it('enlaza con el registro de empresa', async () => {
    await render();

    expect(page.querySelector('a[href="/registro"]')).not.toBeNull();
  });
});
