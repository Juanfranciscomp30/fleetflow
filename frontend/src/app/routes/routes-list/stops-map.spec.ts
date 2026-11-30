import * as L from 'leaflet';
import { toStopCoords } from './stops-map';

describe('StopsMap (spec 016, CA-2)', () => {
  it('CA2_un_pinchazo_en_otra_copia_del_mundo_da_una_longitud_valida', () => {
    expect(toStopCoords(L.latLng(40.4, 356.3))).toEqual([40.4, -3.7]);
  });
});
