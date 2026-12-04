import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { TripsService } from './trips.service';

describe('TripsService (spec 007, CA-7 y CA-8)', () => {
  let service: TripsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(TripsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CA7_pide_los_viajes_en_curso', async () => {
    const result = firstValueFrom(service.activeTrips());
    http.expectOne({ method: 'GET', url: '/api/routes/trips/active' }).flush([]);
    expect(await result).toEqual([]);
  });

  it('CA8_inicia_y_finaliza_viajes_con_POST', async () => {
    const start = firstValueFrom(service.startTrip('r1'));
    http.expectOne({ method: 'POST', url: '/api/routes/r1/trips' }).flush({});
    await start;

    const finish = firstValueFrom(service.finishTrip('t1'));
    http.expectOne({ method: 'POST', url: '/api/routes/trips/t1/finish' }).flush({});
    await finish;
  });
});
