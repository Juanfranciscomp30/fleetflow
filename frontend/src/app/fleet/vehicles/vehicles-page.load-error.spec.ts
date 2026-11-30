import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { throwError } from 'rxjs';
import { emptyState, stats } from '../../design/page.test-helpers';
import { VehiclesPage } from './vehicles-page';
import { VehiclesService } from './vehicles.service';

/** Spec 014, CA-7: si la carga falla no se muestra un estado vacío ni un resumen falsos. */
describe('VehiclesPage: error de carga (spec 014)', () => {
  it('CA7_si falla la carga muestra "No se ha podido cargar" y no el resumen', async () => {
    await TestBed.configureTestingModule({
      imports: [VehiclesPage],
      providers: [
        {
          provide: VehiclesService,
          useValue: { list: vi.fn(() => throwError(() => new HttpErrorResponse({ status: 500 }))) },
        },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(VehiclesPage);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;

    expect(emptyState(page)?.title).toBe('No se ha podido cargar');
    expect(stats(page)).toEqual([]);
    expect(page.querySelector('[role="alert"]')).not.toBeNull();
  });
});
