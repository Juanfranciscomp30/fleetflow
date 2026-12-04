import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of } from 'rxjs';
import { FamilyMap } from './family-map';
import { PublicTracking } from './family-tracking.models';
import { FamilyTrackingPage } from './family-tracking-page';
import { FamilyTrackingService } from './family-tracking.service';

describe('FamilyTrackingPage · aviso de retraso (spec 025, CA-5)', () => {
  const base: PublicTracking = {
    passengerFirstName: 'Lucía',
    routeName: 'Colegio – mañana',
    stopName: 'Plaza Mayor',
    tripStatus: 'InProgress',
    passengerStatus: 'Pending',
    etaMinutes: null,
    bus: null,
    lastUpdateAt: null,
    companyName: 'Autocares Demo',
    boardedAt: null,
    alightedAt: null,
    signalLost: true,
  };

  async function render(state: PublicTracking): Promise<HTMLElement> {
    TestBed.configureTestingModule({
      imports: [FamilyTrackingPage],
      providers: [
        { provide: FamilyTrackingService, useValue: { get: vi.fn(() => of(state)) } },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ token: 'tok' }) } },
        },
      ],
    });
    TestBed.overrideComponent(FamilyTrackingPage, {
      set: { providers: [{ provide: FamilyMap, useValue: { init: vi.fn(), setBus: vi.fn(), destroy: vi.fn() } }] },
    });
    const fixture = TestBed.createComponent(FamilyTrackingPage);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('CA5_spec025_muestra el aviso con el mensaje y unos N minutos de retraso', async () => {
    const page = await render({
      ...base,
      notice: { message: 'Retraso por tráfico en la V-21', delayMinutes: 20, at: '2026-12-04T07:40:00Z' },
    });

    const banner = page.querySelector('.notice');
    expect(banner).not.toBeNull();
    expect(banner!.getAttribute('role')).toBe('alert');
    expect(banner!.textContent).toContain('Retraso por tráfico en la V-21');
    expect(banner!.textContent).toContain('unos 20 minutos de retraso');
  });

  it('CA5_spec025_sin minutos solo muestra el mensaje', async () => {
    const page = await render({
      ...base,
      notice: { message: 'Avería: enviamos otro autobús', delayMinutes: null, at: '2026-12-04T07:40:00Z' },
    });

    expect(page.querySelector('.notice')!.textContent).toContain('Avería: enviamos otro autobús');
    expect(page.querySelector('.notice')!.textContent).not.toContain('minutos de retraso');
  });

  it('CA5_spec025_sin aviso no hay banner', async () => {
    const page = await render({ ...base, notice: null });

    expect(page.querySelector('.notice')).toBeNull();
  });
});
