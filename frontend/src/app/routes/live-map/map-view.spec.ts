import { stopLabel } from './map-view';

describe('MapView (spec 007, CA-7)', () => {
  it('CA7_el_nombre_de_la_parada_se_escapa_en_la_etiqueta', () => {
    const label = stopLabel({ id: 's1', order: 1, name: '<img src=x onerror=alert(1)>', latitude: 0, longitude: 0, scheduledTime: '07:45:00' });

    expect(label).toBe('1. &lt;img src=x onerror=alert(1)&gt; (07:45)');
  });
});
