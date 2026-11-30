import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { throwError } from 'rxjs';
import { AuthService, RegisteredButLoginFailedError } from '../../core/auth.service';
import { RegisterPage } from './register-page';

describe('RegisterPage · empresa creada sin sesión (spec 012)', () => {
  let fixture: ComponentFixture<RegisterPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [RegisterPage],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            register: () => throwError(() => new RegisteredButLoginFailedError()),
            homeUrl: () => '/flota',
          },
        },
      ],
    }).compileComponents();
    TestBed.inject(Router).navigateByUrl = vi.fn((_url: unknown) => Promise.resolve(true)) as never;
    fixture = TestBed.createComponent(RegisterPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  it('CA14_avisa de que la empresa existe y hay que iniciar sesión', async () => {
    const values: Record<string, string> = {
      companyName: 'Acme',
      taxId: 'B12345678',
      adminFullName: 'Ana',
      adminEmail: ' ana@acme.es ',
      adminPassword: 'Secreta123',
    };
    for (const [name, value] of Object.entries(values)) {
      const input = page.querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    }

    Array.from(page.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Crear empresa')!
      .click();
    await fixture.whenStable();

    expect(page.querySelector('[role="alert"]')?.textContent?.trim()).toBe(
      'La empresa se ha creado, pero no se ha podido iniciar sesión. Entra desde "Iniciar sesión".',
    );
  });
});
