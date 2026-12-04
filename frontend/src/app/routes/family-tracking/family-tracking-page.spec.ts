import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of, throwError } from 'rxjs';
import { FamilyMap } from './family-map';
import { PublicTracking } from './family-tracking.models';
import { FamilyTrackingPage } from './family-tracking-page';
import { FamilyTrackingService } from './family-tracking.service';

describe('FamilyTrackingPage (spec 021, CA-3 a CA-7 y CA-12)', () => {
  const base: PublicTracking = {
    passengerFirstName: 'Lucía',
    routeName: 'Colegio – mañana',
    stopName: 'Plaza Mayor',
    tripStatus: 'NoTrip',
    passengerStatus: 'Pending',
    etaMinutes: null,
    bus: null,
    lastUpdateAt: null,
    companyName: 'Autocares Demo',
    boardedAt: null,
    alightedAt: null,
  };

  let get: ReturnType<typeof vi.fn>;
  let map: {
    init: ReturnType<typeof vi.fn>;
    setBus: ReturnType<typeof vi.fn>;
    destroy: ReturnType<typeof vi.fn>;
  };
  let fixture: ComponentFixture<FamilyTrackingPage>;
  let page: HTMLElement;

  async function render(state: PublicTracking | HttpErrorResponse): Promise<void> {
    get = vi.fn(() => (state instanceof HttpErrorResponse ? throwError(() => state) : of(state)));
    map = { init: vi.fn(), setBus: vi.fn(), destroy: vi.fn() };
    TestBed.configureTestingModule({
      imports: [FamilyTrackingPage],
      providers: [
        { provide: FamilyTrackingService, useValue: { get } },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: convertToParamMap({ token: 'tok' }) } },
        },
      ],
    });
    TestBed.overrideComponent(FamilyTrackingPage, {
      set: { providers: [{ provide: FamilyMap, useValue: map }] },
    });
    fixture = TestBed.createComponent(FamilyTrackingPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  const text = () => page.textContent?.replace(/\s+/g, ' ') ?? '';

  afterEach(() => vi.useRealTimers());

  it('CA12_muestra la empresa, la ruta y la parada sin menú ni login', async () => {
    await render(base);

    expect(get).toHaveBeenCalledWith('tok');
    expect(page.querySelector('.company-name')?.textContent?.trim()).toBe('Autocares Demo');
    expect(text()).toContain('Colegio – mañana');
    expect(text()).toContain('Plaza Mayor');
    expect(text()).toContain('Lucía');
    expect(page.querySelector('nav')).toBeNull();
    expect(page.querySelector('input[type="password"]')).toBeNull();
  });

  it('CA3_sin viaje en curso avisa de que aún no ha empezado y no pinta el autobús', async () => {
    await render(base);

    expect(text()).toContain('El viaje aún no ha empezado');
    expect(map.setBus).not.toHaveBeenCalled();
  });

  it('CA4_con el autobús cerca muestra la hora estimada y lo pinta en el mapa', async () => {
    const at = new Date().toISOString();
    await render({
      ...base,
      tripStatus: 'InProgress',
      etaMinutes: 4,
      bus: { latitude: 40.43, longitude: -3.7, at },
      lastUpdateAt: at,
    });

    expect(text()).toContain('4 min');
    expect(map.setBus).toHaveBeenCalledWith(40.43, -3.7);
  });

  it('CA6_sin datos recientes muestra Sin señal del autobús con la hora del último dato', async () => {
    await render({ ...base, tripStatus: 'InProgress', lastUpdateAt: '2026-12-04T07:40:00Z' });

    expect(text()).toContain('Sin señal del autobús');
    expect(text()).toContain('08:40');
  });

  it('CA7_muestra la hora de subida y de bajada en hora de Madrid', async () => {
    await render({
      ...base,
      tripStatus: 'Finished',
      passengerStatus: 'Alighted',
      boardedAt: '2026-12-04T06:52:00Z',
      alightedAt: '2026-12-04T07:15:00Z',
    });

    expect(text()).toContain('Ha subido a las 07:52');
    expect(text()).toContain('Ha bajado a las 08:15');
  });

  it('CA10_un enlace que no vale muestra un aviso claro', async () => {
    await render(new HttpErrorResponse({ status: 404 }));

    expect(text()).toContain('Este enlace ya no es válido');
  });

  it('CA12_se refresca sola cada 15 segundos', async () => {
    vi.useFakeTimers();
    await render(base);
    expect(get).toHaveBeenCalledTimes(1);

    await vi.advanceTimersByTimeAsync(15_000);

    expect(get).toHaveBeenCalledTimes(2);
  });
});
