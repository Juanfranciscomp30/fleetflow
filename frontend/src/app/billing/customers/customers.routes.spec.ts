import { routes } from '../../app.routes';

/** Spec 018, CA-1: /clientes y /datos-fiscales para Admin y Office. */
describe('Rutas de clientes y datos fiscales (spec 018)', () => {
  for (const path of ['clientes', 'datos-fiscales']) {
    it(`CA1_/${path} está protegida y solo la abren Admin y Office`, () => {
      const route = routes.find((r) => r.path === path);

      expect(route?.canActivate?.length).toBe(1);
      expect(route?.data?.['roles']).toEqual(['Admin', 'Office']);
    });
  }
});
