import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { RouteAdminService } from './route-admin.service';

describe('RouteAdminService (spec 016)', () => {
  let service: RouteAdminService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(RouteAdminService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CA1_lista_las_rutas', async () => {
    const result = firstValueFrom(service.list());
    http.expectOne({ method: 'GET', url: '/api/routes' }).flush([]);
    expect(await result).toEqual([]);
  });

  it('CA2_CA3_detalle_alta_y_edicion_con_version', async () => {
    const get = firstValueFrom(service.get('r1'));
    http.expectOne({ method: 'GET', url: '/api/routes/r1' }).flush({ id: 'r1' });
    await get;

    const body = { name: 'Colegio', stops: [], version: 7 };
    const create = firstValueFrom(service.create(body));
    const post = http.expectOne({ method: 'POST', url: '/api/routes' });
    expect(post.request.body).toEqual(body);
    post.flush({ id: 'r2' });
    expect((await create).id).toBe('r2');

    const update = firstValueFrom(service.update('r1', body));
    const put = http.expectOne({ method: 'PUT', url: '/api/routes/r1' });
    expect(put.request.body).toEqual(body);
    put.flush({ id: 'r1' });
    await update;
  });

  it('CA4_asigna_vehiculo_y_conductor', async () => {
    const assign = firstValueFrom(
      service.assign('r1', { vehicleId: 'v1', driverId: null, version: 3 }),
    );
    const req = http.expectOne({ method: 'PUT', url: '/api/routes/r1/assignment' });
    expect(req.request.body).toEqual({ vehicleId: 'v1', driverId: null, version: 3 });
    req.flush({ id: 'r1' });
    await assign;
  });

  it('CA4_vehiculos_y_solo_usuarios_conductores', async () => {
    const vehicles = firstValueFrom(service.vehicles());
    http
      .expectOne({ method: 'GET', url: '/api/fleet/vehicles' })
      .flush([{ id: 'v1', plate: '1234ABC' }]);
    expect(await vehicles).toEqual([{ id: 'v1', plate: '1234ABC' }]);

    const drivers = firstValueFrom(service.drivers());
    http.expectOne({ method: 'GET', url: '/api/users' }).flush([
      { id: 'u1', email: 'a@x.es', fullName: 'Ana', role: 'Admin' },
      { id: 'u2', email: 'c@x.es', fullName: 'Carlos', role: 'Driver' },
    ]);
    expect((await drivers).map((u) => u.fullName)).toEqual(['Carlos']);
  });

  it('CA5_CA6_pasajeros_y_baja', async () => {
    const list = firstValueFrom(service.passengers('r1'));
    http.expectOne({ method: 'GET', url: '/api/routes/r1/passengers' }).flush([]);
    await list;

    const add = firstValueFrom(service.addPassenger('r1', { fullName: 'Lucía', stopId: 's1' }));
    const post = http.expectOne({ method: 'POST', url: '/api/routes/r1/passengers' });
    expect(post.request.body).toEqual({ fullName: 'Lucía', stopId: 's1' });
    post.flush({ id: 'p1' });
    await add;

    const removeP = firstValueFrom(service.removePassenger('r1', 'p1'));
    http.expectOne({ method: 'DELETE', url: '/api/routes/r1/passengers/p1' }).flush(null);
    await removeP;

    const remove = firstValueFrom(service.remove('r1'));
    http.expectOne({ method: 'DELETE', url: '/api/routes/r1' }).flush(null);
    await remove;
  });
});
