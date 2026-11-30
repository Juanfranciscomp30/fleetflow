import { HttpErrorResponse } from '@angular/common/http';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Role } from '../../core/session';
import { fakeSession } from '../../core/session.fixtures';
import { ToastService } from '../../design/toast.service';
import { BillingProfile } from './billing-profile';
import { ProfilePage } from './profile-page';
import { ProfileService } from './profile.service';

/** Spec 018, CA-7: datos fiscales de la empresa. */
describe('ProfilePage (spec 018)', () => {
  const profile: BillingProfile = {
    legalName: 'Autocares Demo S.L.',
    taxId: 'B46000000',
    address: 'C/ Colón 1, Valencia',
    email: 'facturas@autocaresdemo.es',
  };

  let service: { get: ReturnType<typeof vi.fn>; save: ReturnType<typeof vi.fn> };
  let success: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<ProfilePage>;
  let page: HTMLElement;

  async function render(role: Role, current: BillingProfile | null): Promise<void> {
    service = { get: vi.fn(() => of(current)), save: vi.fn(() => of(profile)) };
    success = vi.fn();
    await TestBed.configureTestingModule({
      imports: [ProfilePage],
      providers: [
        { provide: ProfileService, useValue: service },
        { provide: ToastService, useValue: { success, error: vi.fn() } },
        { provide: AuthService, useValue: { user: signal(fakeSession(role).user) } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(ProfilePage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  }

  const input = (name: string) => page.querySelector<HTMLInputElement>(`[name="${name}"]`)!;
  const type = (name: string, value: string) => {
    input(name).value = value;
    input(name).dispatchEvent(new Event('input'));
  };
  const save = () =>
    Array.from(page.querySelectorAll('button')).find(
      (b) => b.textContent?.trim() === 'Guardar datos fiscales',
    );

  it('CA7_sin datos avisa de que hay que completarlos y deja el formulario vacío', async () => {
    await render('Admin', null);

    expect(page.textContent).toContain('Completa los datos fiscales para poder facturar.');
    expect(input('legalName').value).toBe('');
  });

  it('CA7_con datos los muestra', async () => {
    await render('Admin', profile);

    expect(input('legalName').value).toBe('Autocares Demo S.L.');
    expect(input('taxId').value).toBe('B46000000');
  });

  it('CA7_un Admin los guarda con PUT y ve un aviso', async () => {
    await render('Admin', null);

    type('legalName', 'Autocares Demo S.L.');
    type('taxId', 'B46000000');
    type('address', 'C/ Colón 1, Valencia');
    save()!.click();
    await fixture.whenStable();

    expect(service.save).toHaveBeenCalledWith({
      legalName: 'Autocares Demo S.L.',
      taxId: 'B46000000',
      address: 'C/ Colón 1, Valencia',
      email: null,
    });
    expect(success).toHaveBeenCalledWith('Datos fiscales guardados.');
  });

  it('CA7_un Office los ve en solo lectura', async () => {
    await render('Office', profile);

    expect(input('legalName').disabled).toBe(true);
    expect(save()).toBeUndefined();
    expect(page.textContent).toContain('Solo un administrador puede cambiarlos.');
  });

  it('CA7_muestra los errores del servidor al guardar', async () => {
    await render('Admin', null);
    service.save.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: { errors: { TaxId: ['El CIF es obligatorio.'] } },
          }),
      ),
    );
    type('legalName', 'X');
    type('taxId', 'B1');
    type('address', 'Y');
    save()!.click();
    await fixture.whenStable();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain('El CIF es obligatorio.');
  });
});
