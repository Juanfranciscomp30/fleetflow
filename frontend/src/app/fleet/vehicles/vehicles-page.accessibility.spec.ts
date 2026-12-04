import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { Vehicle } from './vehicle';
import { VehiclesPage } from './vehicles-page';
import { VehiclesService } from './vehicles.service';

/** Spec 026, CA-7 (y CA-1 desde la pantalla): plazas de silla de ruedas en la ficha del vehículo. */
describe('VehiclesPage: vehículos adaptados (spec 026)', () => {
  const vehicles: Vehicle[] = [
    {
      id: 'v1',
      plate: '1111AAA',
      brand: 'Mercedes',
      model: 'Sprinter',
      seats: 19,
      wheelchairSpaces: 2,
    },
    { id: 'v2', plate: '2222BBB', brand: 'Volvo', model: '9700', seats: 60, wheelchairSpaces: 0 },
  ];
  let service: Record<'list' | 'create' | 'update' | 'delete', ReturnType<typeof vi.fn>>;
  let page: HTMLElement;
  let fixture: ComponentFixture<VehiclesPage>;

  beforeEach(async () => {
    service = {
      list: vi.fn(() => of(vehicles)),
      create: vi.fn(() => of(vehicles[0])),
      update: vi.fn(() => of(vehicles[0])),
      delete: vi.fn(() => of(undefined)),
    };
    await TestBed.configureTestingModule({
      imports: [VehiclesPage],
      providers: [{ provide: VehiclesService, useValue: service }],
    }).compileComponents();
    fixture = TestBed.createComponent(VehiclesPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  });

  const row = (i: number) => page.querySelectorAll('tbody tr')[i];
  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const click = (text: string, scope: ParentNode = page) =>
    Array.from(scope.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === text)!
      .click();

  it('CA7_la ficha del vehículo adaptado muestra el icono de accesibilidad con sus plazas', () => {
    const badge = row(0).querySelector('.wheelchair');
    expect(badge?.querySelector('app-icon')).not.toBeNull();
    expect(badge?.textContent?.trim()).toBe('2');
    expect(badge?.getAttribute('title')).toBe('2 plazas para silla de ruedas');
    expect(row(1).querySelector('.wheelchair')).toBeNull();
  });

  it('CA1_el formulario envía las plazas de silla al dar de alta', () => {
    type('plate', '3333CCC');
    type('brand', 'Iveco');
    type('model', 'Daily');
    type('seats', '20');
    type('wheelchairSpaces', '2');
    click('Dar de alta');

    expect(service.create).toHaveBeenCalledWith(
      expect.objectContaining({ plate: '3333CCC', wheelchairSpaces: 2 }),
    );
  });

  it('CA1_editar carga las plazas de silla y no deja más de 10', async () => {
    click('Editar', row(0));
    await fixture.whenStable();
    const input = page.querySelector<HTMLInputElement>('input[name="wheelchairSpaces"]')!;
    expect(input.value).toBe('2');

    type('wheelchairSpaces', '11');
    click('Guardar cambios');

    expect(service.update).not.toHaveBeenCalled();
  });
});
