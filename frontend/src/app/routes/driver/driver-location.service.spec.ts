import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { DriverPositionApi } from './driver-location.service';

/** Spec 020, CA-11: la posición del móvil va al endpoint del viaje. */
describe('DriverPositionApi (spec 020, CA-11)', () => {
  it('CA11_envia_la_posicion_del_movil_al_endpoint_del_viaje', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const http = TestBed.inject(HttpTestingController);
    const body = {
      latitude: 40.41,
      longitude: -3.7,
      accuracyMeters: 8,
      at: '2026-12-01T07:50:00.000Z',
    };

    const sent = firstValueFrom(TestBed.inject(DriverPositionApi).send('t1', body));
    const req = http.expectOne({ method: 'POST', url: '/api/routes/trips/t1/position' });
    expect(req.request.body).toEqual(body);
    req.flush(null, { status: 204, statusText: 'No Content' });
    await sent;
  });
});
