import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HomeService } from './home.service';

/** Spec 017, CA-2: los viajes en curso salen de GET /api/routes/trips/active. */
describe('HomeService (spec 017)', () => {
  it('CA2_pide los viajes en curso a /api/routes/trips/active', () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    let result: unknown;

    TestBed.inject(HomeService).activeTrips().subscribe((trips) => (result = trips));
    http.expectOne({ method: 'GET', url: '/api/routes/trips/active' }).flush([]);

    expect(result).toEqual([]);
    http.verify();
  });
});
