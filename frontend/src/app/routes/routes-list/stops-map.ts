import { Injectable } from '@angular/core';
import { RouteStop } from './route-admin.models';

/** Parada tal como la pinta el mapa del editor. */
export type MapStop = Pick<RouteStop, 'name' | 'latitude' | 'longitude'>;

/**
 * Envoltorio de Leaflet para el editor de rutas: pinta las paradas y avisa de cada pinchazo.
 * La página solo habla con esta clase, así sus tests no necesitan un mapa real.
 */
@Injectable()
export class StopsMap {
  init(_element: HTMLElement, _onClick: (latitude: number, longitude: number) => void): void {
    // pendiente
  }

  setStops(_stops: MapStop[]): void {
    // pendiente
  }

  destroy(): void {
    // pendiente
  }
}
