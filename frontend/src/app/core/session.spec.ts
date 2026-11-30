import { homeFor, safeReturnUrl } from './session';

describe('session (spec 012)', () => {
  it('Admin y Office empiezan en Flota; Driver en Incidencias', () => {
    expect(homeFor('Admin')).toBe('/flota');
    expect(homeFor('Office')).toBe('/flota');
    expect(homeFor('Driver')).toBe('/incidencias');
  });

  it('CA5_solo acepta returnUrl internos', () => {
    expect(safeReturnUrl('/facturas?mes=10')).toBe('/facturas?mes=10');
    expect(safeReturnUrl('//evil.example')).toBeNull();
    expect(safeReturnUrl('/\\evil.example')).toBeNull();
    expect(safeReturnUrl('https://evil.example')).toBeNull();
    expect(safeReturnUrl('/login')).toBeNull();
    expect(safeReturnUrl('')).toBeNull();
    expect(safeReturnUrl(null)).toBeNull();
  });
});
