import { Injectable } from '@angular/core';
import * as L from 'leaflet';
import { RouteStop } from './route-admin.models';

/** Parada tal como la pinta el mapa del editor. */
export type MapStop = Pick<RouteStop, 'name' | 'latitude' | 'longitude'>;

/** Centro inicial (Madrid) cuando la ruta aún no tiene paradas. */
const DEFAULT_CENTER: L.LatLngTuple = [40.4168, -3.7038];

/**
 * Envoltorio de Leaflet para el editor de rutas: pinta las paradas numeradas unidas por una línea
 * y avisa de cada pinchazo. La página solo habla con esta clase, así sus tests no necesitan un mapa real.
 */
@Injectable()
export class StopsMap {
  private map: L.Map | null = null;
  private layer: L.LayerGroup | null = null;
  private pending: MapStop[] = [];
  private fitted = false;
  /** Tras el primer pinchazo el mapa ya no se encuadra solo: no salta mientras la oficina trabaja. */
  private clicked = false;

  /** `onClick` devuelve si la página aceptó el pinchazo (añadió la parada). */
  init(element: HTMLElement, onClick: (latitude: number, longitude: number) => boolean): void {
    this.map = L.map(element).setView(DEFAULT_CENTER, 13);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution:
        '&copy; colaboradores de <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
    }).addTo(this.map);
    this.layer = L.layerGroup().addTo(this.map);
    this.map.on('click', (event: L.LeafletMouseEvent) => {
      if (onClick(...toStopCoords(event.latlng))) {
        this.clicked = true;
      }
    });
    this.setStops(this.pending);
  }

  setStops(stops: MapStop[]): void {
    this.pending = stops;
    if (!this.map || !this.layer) {
      return;
    }

    this.layer.clearLayers();
    const points = stops.map((s) => [s.latitude, s.longitude] as L.LatLngTuple);
    if (points.length > 1) {
      L.polyline(points, { className: 'ff-route-line', weight: 4, opacity: 0.7 }).addTo(this.layer);
    }
    stops.forEach((s, i) =>
      L.marker([s.latitude, s.longitude], {
        icon: L.divIcon({
          className: 'ff-stop',
          html: `<span>${i + 1}</span>`,
          iconSize: [26, 26],
          iconAnchor: [13, 13],
        }),
      })
        .bindTooltip(escapeHtml(s.name))
        .addTo(this.layer!),
    );

    // Al abrir una ruta existente se encuadran sus paradas una vez; una ruta nueva no salta al pinchar.
    if (!this.fitted && !this.clicked && points.length > 0) {
      this.fitted = true;
      this.map.fitBounds(L.latLngBounds(points), { padding: [32, 32], maxZoom: 15 });
    }
  }

  destroy(): void {
    this.map?.remove();
    this.map = null;
    this.layer = null;
    this.fitted = false;
    this.clicked = false;
  }
}

/** Coordenadas de un pinchazo. Tras desplazar el mapa más allá del borde del mundo, Leaflet da longitudes fuera de −180..180. */
export function toStopCoords(latlng: L.LatLng): [number, number] {
  const wrapped = latlng.wrap();
  return [round(wrapped.lat), round(wrapped.lng)];
}

/** Seis decimales (unos 10 cm): suficiente para una parada. */
function round(value: number): number {
  return Math.round(value * 1e6) / 1e6;
}

function escapeHtml(text: string): string {
  return text.replace(
    /[&<>"']/g,
    (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!,
  );
}
