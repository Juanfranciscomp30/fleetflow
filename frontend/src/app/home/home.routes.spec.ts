import { routes } from '../app.routes';

/** Spec 017, CA-1: /inicio solo para Admin y Office. */
describe('Ruta /inicio (spec 017)', () => {
  it('CA1_/inicio está protegida y solo la abren Admin y Office', () => {
    const route = routes.find((r) => r.path === 'inicio');

    expect(route?.canActivate?.length).toBe(1);
    expect(route?.data?.['roles']).toEqual(['Admin', 'Office']);
  });
});
