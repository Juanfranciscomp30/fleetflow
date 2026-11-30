import { homeFor, safeReturnUrl } from './session';

describe('session (spec 012)', () => {
  it('CA1_Admin y Office empiezan en el panel de inicio; Driver en Mi ruta (spec 019)', () => {
    expect(homeFor('Admin')).toBe('/inicio');
    expect(homeFor('Office')).toBe('/inicio');
    expect(homeFor('Driver')).toBe('/conductor');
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
