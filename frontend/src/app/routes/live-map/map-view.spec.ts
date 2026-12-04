import { stopLabel, vehicleLabel, vehiclePopup } from './map-view';
import { VehicleMarker } from './tracking.models';

describe('MapView (spec 007, CA-7)', () => {
  it('CA7_el_nombre_de_la_parada_se_escapa_en_la_etiqueta', () => {
    const label = stopLabel({
      id: 's1',
      order: 1,
      name: '<img src=x onerror=alert(1)>',
      latitude: 0,
      longitude: 0,
      scheduledTime: '07:45:00',
    });

    expect(label).toBe('1. &lt;img src=x onerror=alert(1)&gt; (07:45)');
  });
});

describe('MapView (spec 020, CA-13)', () => {
  const vehicle: VehicleMarker = {
    tripId: 't1',
    routeName: 'Colegio',
    latitude: 40.41,
    longitude: -3.7,
    passengersOnBoard: 2,
    nextStopName: 'Plaza',
  };

  it('CA13_con_posicion_del_movil_el_marcador_y_la_ficha_dicen_GPS_del_movil', () => {
    const device = { ...vehicle, source: 'Device' as const };

    expect(vehicleLabel(device)).toContain('GPS del móvil');
    expect(vehiclePopup(device)).toContain('GPS del móvil');
  });

  it('CA13_con_posicion_simulada_o_desconocida_no_se_indica_nada', () => {
    expect(vehicleLabel({ ...vehicle, source: 'Simulated' })).not.toContain('GPS');
    expect(vehiclePopup({ ...vehicle, source: 'Simulated' })).not.toContain('GPS');
    expect(vehiclePopup(vehicle)).toBe('Colegio · 2 a bordo<br>Siguiente: Plaza');
  });
});
