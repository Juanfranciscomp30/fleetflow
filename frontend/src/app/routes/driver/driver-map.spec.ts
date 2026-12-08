import { DriverMap } from './driver-map';
import { RouteStop } from '../live-map/tracking.models';

describe('DriverMap (spec 027)', () => {
  const stops: RouteStop[] = [
    { id: 's1', order: 1, name: 'Plaza', latitude: 39.47, longitude: -0.37, scheduledTime: null },
    { id: 's2', order: 2, name: 'Colegio', latitude: 39.48, longitude: -0.4, scheduledTime: null },
  ];
  let element: HTMLElement;
  let map: DriverMap;

  beforeEach(() => {
    element = document.createElement('div');
    element.style.width = '400px';
    element.style.height = '300px';
    document.body.appendChild(element);
    map = new DriverMap();
    map.attach(element);
  });

  afterEach(() => {
    map.destroy();
    element.remove();
  });

  const stopMarkers = () => element.querySelectorAll('.driver-stop');

  it('CA3_una_actualizacion_no_rehace_las_paradas_y_cambia_el_contador', () => {
    map.showRoute('r1', stops, [{ stopId: 's1', names: ['Lucía', 'Hugo'] }]);
    expect(stopMarkers()).toHaveLength(2);
    expect(element.querySelector('.driver-stop__count')?.textContent).toBe('2');
    const line = element.querySelector('path');

    map.showRoute('r1', stops, [{ stopId: 's1', names: ['Hugo'] }]);

    expect(stopMarkers()).toHaveLength(2);
    expect(element.querySelector('path')).toBe(line);
    expect(element.querySelector('.driver-stop__count')?.textContent).toBe('1');
  });

  it('CA3_una_ficha_abierta_sigue_abierta_y_se_actualiza', () => {
    map.showRoute('r1', stops, [{ stopId: 's1', names: ['Lucía', 'Hugo'] }]);
    (stopMarkers()[0] as HTMLElement).click();
    expect(element.querySelector('.leaflet-popup-content')?.textContent).toContain('Lucía, Hugo');

    map.showRoute('r1', stops, [{ stopId: 's1', names: ['Hugo'] }]);

    expect(element.querySelector('.leaflet-popup-content')?.textContent).toContain('Recoger: Hugo');
  });
});
