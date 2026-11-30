import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Vehicle } from './vehicle';
import { VehiclesService } from './vehicles.service';

describe('VehiclesService (spec 002)', () => {
  let service: VehiclesService;
  let http: HttpTestingController;

  const vehicle: Vehicle = { id: 'v1', plate: '1234ABC', brand: 'Mercedes', model: 'Tourismo', seats: 55 };
  const body = { plate: '1234 abc', brand: 'Mercedes', model: 'Tourismo', seats: 55 };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(VehiclesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('CA12 lista los vehículos con GET /api/fleet/vehicles', async () => {
    const result = firstValueFrom(service.list());

    http.expectOne({ method: 'GET', url: '/api/fleet/vehicles' }).flush([vehicle]);

    expect(await result).toEqual([vehicle]);
  });

  it('CA12 da de alta con POST y sin tenantId en el cuerpo', async () => {
    const result = firstValueFrom(service.create(body));

    const req = http.expectOne({ method: 'POST', url: '/api/fleet/vehicles' });
    expect(req.request.body).toEqual(body);
    expect(req.request.body).not.toHaveProperty('tenantId');
    req.flush(vehicle);

    expect(await result).toEqual(vehicle);
  });

  it('CA12 edita con PUT /api/fleet/vehicles/{id}', async () => {
    const result = firstValueFrom(service.update('v1', body));

    http.expectOne({ method: 'PUT', url: '/api/fleet/vehicles/v1' }).flush(vehicle);

    expect(await result).toEqual(vehicle);
  });

  it('CA12 da de baja con DELETE /api/fleet/vehicles/{id}', async () => {
    const result = firstValueFrom(service.delete('v1'));

    http.expectOne({ method: 'DELETE', url: '/api/fleet/vehicles/v1' }).flush(null, { status: 204, statusText: 'No Content' });

    expect(await result).toBeNull();
  });
});
