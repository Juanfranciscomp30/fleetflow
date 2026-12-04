import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { DriverTripsService } from './driver-trips.service';

describe('DriverTripsService (spec 015)', () => {
  let service: DriverTripsService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(DriverTripsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CA3_pide_las_rutas_del_conductor', async () => {
    const result = firstValueFrom(service.myRoutes());
    http.expectOne({ method: 'GET', url: '/api/routes/mine' }).flush([]);
    expect(await result).toEqual([]);
  });

  it('CA4_el_viaje_en_curso_es_null_si_la_api_responde_404', async () => {
    const result = firstValueFrom(service.currentTrip('r1'));
    http
      .expectOne({ method: 'GET', url: '/api/routes/r1/trips/current' })
      .flush(null, { status: 404, statusText: 'Not Found' });
    expect(await result).toBeNull();
  });

  it('CA4_CA5_CA6_inicia_registra_y_finaliza_con_los_endpoints_de_viajes', async () => {
    const start = firstValueFrom(service.start('r1'));
    http.expectOne({ method: 'POST', url: '/api/routes/r1/trips' }).flush({ id: 't1' });
    await start;

    const record = firstValueFrom(service.record('t1', 'p1', 'Boarded'));
    const req = http.expectOne({ method: 'POST', url: '/api/routes/trips/t1/boardings' });
    expect(req.request.body).toEqual({ passengerId: 'p1', kind: 'Boarded' });
    req.flush({ id: 't1' });
    await record;

    const finish = firstValueFrom(service.finish('t1'));
    http.expectOne({ method: 'POST', url: '/api/routes/trips/t1/finish' }).flush({ id: 't1' });
    await finish;
  });
});
