import { Injectable } from '@angular/core';
import * as L from 'leaflet';

/**
 * Mapa de la página de la familia (spec 021): solo el autobús, y solo cuando el backend lo envía
 * (cerca de la parada y con datos recientes). Envoltorio de Leaflet para que los tests no necesiten un mapa real.
 */
@Injectable()
export class FamilyMap {
  private map: L.Map | null = null;
  private bus: L.Marker | null = null;

  init(element: HTMLElement): void {
    this.map = L.map(element, { zoomControl: false }).setView([40.4168, -3.7038], 15);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution:
        '&copy; colaboradores de <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
    }).addTo(this.map);
  }

  setBus(latitude: number, longitude: number): void {
    if (!this.map) {
      return;
    }

    const position: L.LatLngTuple = [latitude, longitude];
    if (this.bus) {
      this.bus.setLatLng(position);
    } else {
      const icon = L.divIcon({
        className: 'family-bus',
        html: '🚌',
        iconSize: [36, 36],
        iconAnchor: [18, 18],
      });
      this.bus = L.marker(position, { icon, title: 'Autobús' }).addTo(this.map);
    }
    this.map.panTo(position);
    // El contenedor aparece cuando llega la primera posición: Leaflet necesita recalcular su tamaño.
    this.map.invalidateSize();
  }

  destroy(): void {
    this.map?.remove();
    this.map = null;
    this.bus = null;
  }
}
