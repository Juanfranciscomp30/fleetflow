import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { InvoicesPage } from '../billing/invoices/invoices-page';
import { InvoicesService } from '../billing/invoices/invoices.service';
import { IncidentsPage } from '../incidents/incidents-page';
import { IncidentsService } from '../incidents/incidents.service';

/** Spec 014: tras un fallo de carga, "Reintentar" con éxito quita la alerta de error. */
describe('Reintentar la carga (spec 014)', () => {
  const failing = () => throwError(() => new HttpErrorResponse({ status: 500 }));

  async function retry(component: unknown, token: unknown, list: ReturnType<typeof vi.fn>) {
    await TestBed.configureTestingModule({
      imports: [component as never],
      providers: [{ provide: token, useValue: { list, vehicles: vi.fn(() => of([])) } }],
    }).compileComponents();
    const fixture = TestBed.createComponent(component as never);
    await fixture.whenStable();
    const page = fixture.nativeElement as HTMLElement;
    expect(page.querySelector('[role="alert"]')).not.toBeNull();

    Array.from(page.querySelectorAll('button'))
      .find((b) => b.textContent?.trim() === 'Reintentar')!
      .click();
    await fixture.whenStable();
    return page;
  }

  it('CA6_Facturas: al reintentar con éxito desaparece el error', async () => {
    const list = vi.fn().mockReturnValueOnce(failing()).mockReturnValue(of([]));

    const page = await retry(InvoicesPage, InvoicesService, list);

    expect(page.querySelector('[role="alert"]')).toBeNull();
  });

  it('CA6_Incidencias: al reintentar con éxito desaparece el error', async () => {
    const list = vi.fn().mockReturnValueOnce(failing()).mockReturnValue(of([]));

    const page = await retry(IncidentsPage, IncidentsService, list);

    expect(page.querySelector('[role="alert"]')).toBeNull();
  });
});
