import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { fakeSession } from '../../core/session.fixtures';
import { RegisterPage } from './register-page';

describe('RegisterPage (spec 012)', () => {
  let auth: { register: ReturnType<typeof vi.fn>; homeUrl: ReturnType<typeof vi.fn> };
  let navigate: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<RegisterPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    auth = {
      register: vi.fn(() => of(fakeSession('Admin'))),
      homeUrl: vi.fn(() => '/flota'),
    };

    await TestBed.configureTestingModule({
      imports: [RegisterPage],
      providers: [provideRouter([]), { provide: AuthService, useValue: auth }],
    }).compileComponents();

    navigate = vi.fn((_url: unknown) => Promise.resolve(true));
    TestBed.inject(Router).navigateByUrl = navigate as unknown as Router['navigateByUrl'];

    fixture = TestBed.createComponent(RegisterPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  const fill = () => {
    type('companyName', 'Autocares Acme');
    type('taxId', 'B12345678');
    type('adminFullName', 'Ana Pérez');
    type('adminEmail', 'ana@acme.es');
    type('adminPassword', 'Secreta123');
  };

  const submit = async () => {
    const button = Array.from(page.querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === 'Crear empresa',
    );
    button!.click();
    await fixture.whenStable();
  };

  const alert = () => page.querySelector('[role="alert"]')?.textContent?.trim();

  it('CA14_con datos válidos crea la empresa, entra y va a /flota', async () => {
    fill();

    await submit();

    expect(auth.register).toHaveBeenCalledWith({
      companyName: 'Autocares Acme',
      taxId: 'B12345678',
      adminFullName: 'Ana Pérez',
      adminEmail: 'ana@acme.es',
      adminPassword: 'Secreta123',
    });
    expect(navigate).toHaveBeenCalledWith('/flota');
  });

  it('CA14_no llama a la API si falta algún campo o la contraseña no cumple la política', async () => {
    await submit();
    fill();
    type('adminPassword', 'corta');
    await submit();

    expect(auth.register).not.toHaveBeenCalled();
  });

  it('CA15_con CIF o email repetido muestra el detalle del ProblemDetails', async () => {
    auth.register.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 409,
            error: { title: 'CIF ya registrado', detail: 'Ya existe una empresa con el CIF B12345678.' },
          }),
      ),
    );
    fill();

    await submit();

    expect(alert()).toBe('Ya existe una empresa con el CIF B12345678.');
    expect(navigate).not.toHaveBeenCalled();
  });

  it('CA15_un 409 sin detalle muestra un mensaje genérico', async () => {
    auth.register.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));
    fill();

    await submit();

    expect(alert()).toBe('Ese CIF o email ya está registrado.');
  });

  it('muestra los errores por campo de un 400', async () => {
    auth.register.mockReturnValue(
      throwError(
        () => new HttpErrorResponse({ status: 400, error: { errors: { taxId: ['El CIF no es válido.'] } } }),
      ),
    );
    fill();

    await submit();

    expect(alert()).toBe('El CIF no es válido.');
  });

  it('enlaza con el login', () => {
    expect(page.querySelector('a[href="/login"]')).not.toBeNull();
  });
});
