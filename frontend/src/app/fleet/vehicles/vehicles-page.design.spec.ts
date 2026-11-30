import { TestBed } from '@angular/core/testing';
import { of, Subject } from 'rxjs';
import { Vehicle } from './vehicle';
import { VehiclesPage } from './vehicles-page';
import { VehiclesService } from './vehicles.service';
import { emptyState, stats } from '../../design/page.test-helpers';

/** Spec 014, CA-6, CA-7 y CA-8 en Flota. */
describe('VehiclesPage: diseño (spec 014)', () => {
  async function render(list: () => unknown): Promise<HTMLElement> {
    await TestBed.configureTestingModule({
      imports: [VehiclesPage],
      providers: [{ provide: VehiclesService, useValue: { list: vi.fn(list) } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(VehiclesPage);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  it('CA6_mientras carga muestra el esqueleto con role="status"', async () => {
    const page = await render(() => new Subject<Vehicle[]>());

    const status = page.querySelector('.skeleton[role="status"]');
    expect(status?.textContent).toContain('Cargando…');
  });

  it('CA7_sin vehículos muestra el estado vacío', async () => {
    const page = await render(() => of([]));

    expect(emptyState(page)).toEqual({
      icon: true,
      title: 'Todavía no hay vehículos',
      text: expect.stringContaining('Da de alta'),
    });
  });

  it('CA8_resume el número de vehículos y las plazas totales', async () => {
    const page = await render(() =>
      of<Vehicle[]>([
        { id: 'v1', plate: '1111AAA', brand: 'Mercedes', model: 'Tourismo', seats: 55 },
        { id: 'v2', plate: '2222BBB', brand: 'Volvo', model: '9700', seats: 60 },
      ]),
    );

    expect(stats(page)).toEqual([
      ['Vehículos', '2'],
      ['Plazas totales', '115'],
    ]);
  });
});
