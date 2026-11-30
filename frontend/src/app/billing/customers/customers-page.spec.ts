import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { emptyState, stats } from '../../design/page.test-helpers';
import { ToastService } from '../../design/toast.service';
import { Customer } from './customer';
import { CustomersPage } from './customers-page';
import { CustomersService } from './customers.service';

/** Spec 018, CA-2 a CA-6: clientes y tarifas. */
describe('CustomersPage (spec 018)', () => {
  const customers: Customer[] = [
    {
      id: 'c1',
      name: 'Colegio Sol',
      taxId: 'G46000001',
      email: 'admin@colegiosol.es',
      address: 'Valencia',
      tariffs: [
        {
          description: 'Ruta escolar',
          routeId: null,
          monthlyFee: 1200,
          pricePerPassenger: 10,
          passengers: 23,
        },
        {
          description: 'Excursiones',
          routeId: null,
          monthlyFee: 300,
          pricePerPassenger: 0,
          passengers: 0,
        },
      ],
    },
    {
      id: 'c2',
      name: 'Logística Turia',
      taxId: null,
      email: 'rrhh@turia.es',
      address: null,
      tariffs: [
        {
          description: 'Lanzadera',
          routeId: null,
          monthlyFee: 2215,
          pricePerPassenger: 0,
          passengers: 0,
        },
      ],
    },
  ];

  let service: {
    list: ReturnType<typeof vi.fn>;
    create: ReturnType<typeof vi.fn>;
    update: ReturnType<typeof vi.fn>;
  };
  let success: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<CustomersPage>;
  let page: HTMLElement;

  async function render(list: () => unknown = () => of(customers)): Promise<void> {
    service = {
      list: vi.fn(list),
      create: vi.fn(() => of(customers[0])),
      update: vi.fn(() => of(customers[0])),
    };
    success = vi.fn();
    await TestBed.configureTestingModule({
      imports: [CustomersPage],
      providers: [
        { provide: CustomersService, useValue: service },
        { provide: ToastService, useValue: { success, error: vi.fn() } },
      ],
    }).compileComponents();
    fixture = TestBed.createComponent(CustomersPage);
    page = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
  }

  const rows = () =>
    Array.from(page.querySelectorAll('tbody tr')).map((tr) =>
      Array.from(tr.querySelectorAll('td'))
        .slice(0, 5)
        .map((td) => td.textContent?.replace(/\s+/g, ' ').trim()),
    );
  const type = (name: string, value: string) => {
    const input = page.querySelector<HTMLInputElement>(`[name="${name}"]`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  };
  const button = (text: string, scope: ParentNode = page) =>
    Array.from(scope.querySelectorAll('button')).find((b) => b.textContent?.trim() === text);
  const click = async (text: string, scope?: ParentNode) => {
    button(text, scope)!.click();
    await fixture.whenStable();
  };

  it('CA2_lista los clientes con CIF, email, tarifas e importe mensual estimado', async () => {
    await render();

    expect(rows()).toEqual([
      ['Colegio Sol', 'G46000001', 'admin@colegiosol.es', '2', '1.730,00 €'],
      ['Logística Turia', '—', 'rrhh@turia.es', '1', '2.215,00 €'],
    ]);
    expect(stats(page)).toEqual([
      ['Clientes', '2'],
      ['Facturación mensual estimada', '3.945,00 €'],
    ]);
  });

  it('CA3_da de alta un cliente con sus tarifas, avisa y recarga', async () => {
    await render();

    type('name', 'Ayuntamiento de Paterna');
    type('taxId', 'P4619100A');
    type('email', 'contratacion@paterna.es');
    await click('Añadir tarifa');
    type('tariffDescription-0', 'Transporte adaptado');
    type('tariffMonthlyFee-0', '900');
    type('tariffPricePerPassenger-0', '5');
    type('tariffPassengers-0', '12');
    await click('Guardar cliente');

    expect(service.create).toHaveBeenCalledWith({
      name: 'Ayuntamiento de Paterna',
      taxId: 'P4619100A',
      email: 'contratacion@paterna.es',
      address: null,
      tariffs: [
        {
          description: 'Transporte adaptado',
          routeId: null,
          monthlyFee: 900,
          pricePerPassenger: 5,
          passengers: 12,
        },
      ],
    });
    expect(success).toHaveBeenCalledWith('Cliente Ayuntamiento de Paterna guardado.');
    expect(service.list).toHaveBeenCalledTimes(2);
  });

  it('CA4_edita un cliente: carga sus tarifas, quita una y guarda con PUT', async () => {
    await render();

    await click('Editar', page.querySelectorAll('tbody tr')[0]);
    expect(page.querySelector<HTMLInputElement>('[name="name"]')!.value).toBe('Colegio Sol');
    expect(page.querySelector<HTMLInputElement>('[name="tariffDescription-1"]')!.value).toBe(
      'Excursiones',
    );

    await click('Quitar', page.querySelectorAll('.tariff-row')[1]);
    await click('Guardar cliente');

    expect(service.update).toHaveBeenCalledWith('c1', {
      name: 'Colegio Sol',
      taxId: 'G46000001',
      email: 'admin@colegiosol.es',
      address: 'Valencia',
      tariffs: [
        {
          description: 'Ruta escolar',
          routeId: null,
          monthlyFee: 1200,
          pricePerPassenger: 10,
          passengers: 23,
        },
      ],
    });
  });

  it('CA5_muestra los errores de validación del servidor', async () => {
    await render();
    service.create.mockReturnValue(
      throwError(
        () =>
          new HttpErrorResponse({
            status: 400,
            error: {
              errors: {
                'Tariffs[0]': [
                  'La tarifa debe tener cuota mensual o precio por pasajero con pasajeros.',
                ],
              },
            },
          }),
      ),
    );

    type('name', 'Nuevo');
    type('email', 'a@b.es');
    await click('Guardar cliente');

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'La tarifa debe tener cuota mensual',
    );
  });

  it('CA5_avisa si ya existe un cliente con ese nombre (409)', async () => {
    await render();
    service.create.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409 })));

    type('name', 'Colegio Sol');
    type('email', 'a@b.es');
    await click('Guardar cliente');

    expect(page.querySelector('[role="alert"]')?.textContent).toContain(
      'Ya existe un cliente con ese nombre.',
    );
  });

  it('CA6_mientras carga muestra el esqueleto', async () => {
    await render(() => new Subject());

    expect(page.querySelector('.skeleton[role="status"]')?.textContent).toContain('Cargando…');
  });

  it('CA6_sin clientes muestra el estado vacío', async () => {
    await render(() => of([]));

    expect(emptyState(page)).toEqual({
      icon: true,
      title: 'Todavía no hay clientes',
      text: expect.stringContaining('facturar'),
    });
  });
});
