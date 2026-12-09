import { HttpErrorResponse } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { throwError } from 'rxjs';
import { FamilyMap } from './family-map';
import { FamilyTrackingPage } from './family-tracking-page';
import { FamilyTrackingService } from './family-tracking.service';

/** Spec 028, CA-9: el enlace del curso pasado avisa a la familia de que pida el nuevo. */
describe('FamilyTrackingPage · enlace caducado al acabar el curso (spec 028)', () => {
  let get: ReturnType<typeof vi.fn>;
  let fixture: ComponentFixture<FamilyTrackingPage>;
  let page: HTMLElement;

  beforeEach(async () => {
    vi.useFakeTimers();
    get = vi.fn(() => throwError(() => new HttpErrorResponse({ status: 410 })));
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
      set: {
        providers: [
          { provide: FamilyMap, useValue: { init: vi.fn(), setBus: vi.fn(), destroy: vi.fn() } },
        ],
      },
    });
    fixture = TestBed.createComponent(FamilyTrackingPage);
    page = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  });

  afterEach(() => vi.useRealTimers());

  it('CA9_un 410 muestra que el enlace era del curso pasado y deja de refrescar', async () => {
    const alert = page.querySelector('[role="alert"]');
    expect(alert?.textContent).toContain('Este enlace era del curso pasado y ya no funciona');
    expect(alert?.textContent).toContain('Pide a la empresa el enlace del curso nuevo');

    await vi.advanceTimersByTimeAsync(30_000);

    expect(get).toHaveBeenCalledTimes(1);
  });
});
