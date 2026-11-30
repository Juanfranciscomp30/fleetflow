import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ToastService } from '../../design/toast.service';
import { Vehicle } from './vehicle';
import { VehiclesPage } from './vehicles-page';
import { VehiclesService } from './vehicles.service';

/** Spec 017, CA-7: Flota confirma con un aviso el alta, la edición y la baja. */
describe('VehiclesPage: avisos (spec 017)', () => {
  const vehicle: Vehicle = { id: 'v1', plate: '1111AAA', brand: 'Mercedes', model: 'Tourismo', seats: 55 };
  let success: ReturnType<typeof vi.fn>;
  let page: HTMLElement;
  let fixture: ReturnType<typeof TestBed.createComponent<VehiclesPage>>;

  beforeEach(async () => {
    success = vi.fn();
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    await TestBed.configureTestingModule({
      imports: [VehiclesPage],
      providers: [
        {
          provide: VehiclesService,
          useValue: {
            list: vi.fn(() => of([vehicle])),
            create: vi.fn(() => of(vehicle)),
            update: vi.fn(() => of(vehicle)),
            delete: vi.fn(() => of(undefined)),
          },
        },
        { provide: ToastService, useValue: { success, error: vi.fn() } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(VehiclesPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  afterEach(() => vi.restoreAllMocks());

  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const click = (text: string) =>
    Array.from(page.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === text)!
      .click();

  it('CA7_avisa al dar de alta', () => {
    type('plate', '3333CCC');
    type('brand', 'Irizar');
    type('model', 'i6s');
    type('seats', '59');
    click('Dar de alta');

    expect(success).toHaveBeenCalledWith('Vehículo 3333CCC dado de alta.');
  });

  it('CA7_avisa al guardar cambios', async () => {
    click('Editar');
    await fixture.whenStable();
    click('Guardar cambios');

    expect(success).toHaveBeenCalledWith('Cambios de 1111AAA guardados.');
  });

  it('CA7_avisa al dar de baja', () => {
    click('Dar de baja');

    expect(success).toHaveBeenCalledWith('Vehículo 1111AAA dado de baja.');
  });
});
