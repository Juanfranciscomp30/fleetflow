import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { Vehicle } from './vehicle';
import { VehiclesPage } from './vehicles-page';
import { VehiclesService } from './vehicles.service';

describe('VehiclesPage (spec 002, CA-12)', () => {
  const vehicles: Vehicle[] = [
    { id: 'v1', plate: '1111AAA', brand: 'Mercedes', model: 'Tourismo', seats: 55 },
    { id: 'v2', plate: '2222BBB', brand: 'Volvo', model: '9700', seats: 60 },
  ];

  let service: {
    list: ReturnType<typeof vi.fn>;
    create: ReturnType<typeof vi.fn>;
    update: ReturnType<typeof vi.fn>;
    delete: ReturnType<typeof vi.fn>;
  };
  let fixture: ComponentFixture<VehiclesPage>;
  let page: HTMLElement;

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

  const rows = () =>
    Array.from(page.querySelectorAll('tbody tr')).map((tr) =>
      Array.from(tr.querySelectorAll('td'))
        .slice(0, 4)
        .map((td) => td.textContent?.trim()),
    );

  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement>(`input[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };

  const click = (text: string, row?: number) => {
    const scope = row === undefined ? page : page.querySelectorAll('tbody tr')[row];
    const button = Array.from(scope.querySelectorAll('button')).find((b) => b.textContent?.trim() === text);
    button!.click();
  };

  it('CA12_muestra una tabla con matrícula, marca, modelo y plazas', () => {
    expect(rows()).toEqual([
      ['1111AAA', 'Mercedes', 'Tourismo', '55'],
      ['2222BBB', 'Volvo', '9700', '60'],
    ]);
  });

  it('CA12_muestra un aviso cuando la empresa no tiene vehículos', async () => {
    service.list.mockReturnValue(of([]));
    fixture = TestBed.createComponent(VehiclesPage);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Todavía no hay vehículos');
  });

  it('CA12_da de alta un vehículo y recarga el listado', async () => {
    type('plate', '1234 abc');
    type('brand', 'Iveco');
    type('model', 'Magelys');
    type('seats', '50');
    click('Dar de alta');
    await fixture.whenStable();

    expect(service.create).toHaveBeenCalledWith({ plate: '1234 abc', brand: 'Iveco', model: 'Magelys', seats: 50 });
    expect(service.list).toHaveBeenCalledTimes(2);
  });

  it('CA12_no llama a la API si el formulario no es válido', async () => {
    click('Dar de alta');
    await fixture.whenStable();

    expect(service.create).not.toHaveBeenCalled();
  });

  it('CA12_edita un vehículo: carga sus datos en el formulario y guarda con PUT', async () => {
    click('Editar', 1);
    await fixture.whenStable();
    expect(page.querySelector<HTMLInputElement>('input[name="plate"]')!.value).toBe('2222BBB');

    type('seats', '62');
    click('Guardar cambios');
    await fixture.whenStable();

    expect(service.update).toHaveBeenCalledWith('v2', { plate: '2222BBB', brand: 'Volvo', model: '9700', seats: 62 });
  });

  it('CA12_da de baja un vehículo tras confirmar', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);

    click('Dar de baja', 0);
    await fixture.whenStable();

    expect(service.delete).toHaveBeenCalledWith('v1');
    expect(service.list).toHaveBeenCalledTimes(2);
  });

  it('CA12_no da de baja si se cancela la confirmación', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(false);

    click('Dar de baja', 0);
    await fixture.whenStable();

    expect(service.delete).not.toHaveBeenCalled();
  });

  it('CA12_no acepta una matrícula que el backend rechazaría', async () => {
    type('plate', '----');
    type('brand', 'Iveco');
    type('model', 'Magelys');
    type('seats', '50');
    click('Dar de alta');
    await fixture.whenStable();
    expect(service.create).not.toHaveBeenCalled();

    type('plate', '1234567890ABCDEF');
    click('Dar de alta');
    await fixture.whenStable();
    expect(service.create).not.toHaveBeenCalled();
  });

  it('CA12_si el vehículo ya no existe (404) avisa y recarga el listado', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    service.delete.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 404 })));

    click('Dar de baja', 0);
    await fixture.whenStable();

    expect(service.list).toHaveBeenCalledTimes(2);
  });

  it('CA12_distingue un error del servidor de un fallo de conexión', async () => {
    service.list.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 500 })));
    fixture = TestBed.createComponent(VehiclesPage);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[role="alert"]')?.textContent).toContain('Error del servidor');
  });

  it('CA12_avisa de la matrícula repetida cuando la API responde 409', async () => {
    service.create.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));
    type('plate', '1111AAA');
    type('brand', 'Iveco');
    type('model', 'Magelys');
    type('seats', '50');

    click('Dar de alta');
    await fixture.whenStable();

    expect(page.querySelector('[role="alert"]')?.textContent).toContain('Ya existe un vehículo con esa matrícula');
  });
});
