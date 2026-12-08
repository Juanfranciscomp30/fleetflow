import { Injectable } from '@angular/core';
import * as L from 'leaflet';
import { RouteStop } from '../live-map/tracking.models';

/** Pasajeros que quedan por recoger en una parada (spec 027, CA-3). */
export interface StopPickups {
  stopId: string;
  names: string[];
}

/** Posición del autobús en el mapa del conductor (spec 027, CA-4). */
export interface BusPosition {
  latitude: number;
  longitude: number;
}

/**
 * Mapa de Mi ruta (spec 027): paradas de la ruta, quién se recoge en cada una y el autobús.
 * Envoltorio de Leaflet para que los tests de la página no necesiten un mapa real (jsdom no lo pinta).
 */
@Injectable()
export class DriverMap {
  private map: L.Map | null = null;
  private element: HTMLElement | null = null;
  private routeLayer: L.LayerGroup | null = null;
  private routeKey: string | null = null;
  private bus: L.Marker | null = null;
  private readonly stopMarkers = new Map<
    string,
    { marker: L.Marker; pending: number; popup: string }
  >();

  /** Crea el mapa en el elemento; si ya estaba en otro (Angular lo volvió a pintar), lo rehace. */
  attach(element: HTMLElement): void {
    if (this.map && this.element === element) {
      return;
    }

    this.destroy();
    this.element = element;
    this.map = L.map(element).setView([40.4168, -3.7038], 13);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution:
        '&copy; colaboradores de <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
    }).addTo(this.map);
  }

  /**
   * Pinta la ruta con sus paradas. La capa solo se rehace (y se encuadra) al cambiar de ruta o de paradas;
   * en cada actualización se cambian el icono y la ficha de cada parada, así una ficha abierta no se cierra.
   */
  showRoute(routeId: string, stops: RouteStop[], pickups: StopPickups[]): void {
    if (!this.map) {
      return;
    }

    const ordered = [...stops].sort((a, b) => a.order - b.order);
    const key = `${routeId}|${ordered.map((s) => `${s.id}:${s.latitude}:${s.longitude}`).join(',')}`;
    if (this.routeKey !== key) {
      this.routeLayer?.remove();
      this.stopMarkers.clear();
      const points = ordered.map((s) => [s.latitude, s.longitude] as L.LatLngTuple);
      this.routeLayer = L.layerGroup([
        L.polyline(points, { color: '#2563eb', weight: 5, opacity: 0.7 }),
        ...ordered.map((s) => {
          const marker = L.marker([s.latitude, s.longitude], {
            icon: stopIcon(s.order, 0),
            title: s.name,
          }).bindPopup(stopPopup(s, []));
          this.stopMarkers.set(s.id, { marker, pending: -1, popup: '' });
          return marker;
        }),
      ]).addTo(this.map);
      if (points.length > 0) {
        this.map.fitBounds(L.latLngBounds(points), { padding: [24, 24], maxZoom: 15 });
      }
      this.routeKey = key;
      // En el móvil el contenedor puede cambiar de tamaño al aparecer la lista: Leaflet debe recalcularlo.
      this.map.invalidateSize();
    }

    const byStop = new Map(pickups.map((p) => [p.stopId, p.names]));
    for (const s of ordered) {
      const entry = this.stopMarkers.get(s.id);
      if (!entry) {
        continue;
      }
      const names = byStop.get(s.id) ?? [];
      const popup = stopPopup(s, names);
      if (entry.pending !== names.length) {
        entry.marker.setIcon(stopIcon(s.order, names.length));
        entry.pending = names.length;
      }
      if (entry.popup !== popup) {
        entry.marker.setPopupContent(popup);
        entry.popup = popup;
      }
    }
  }

  setBus(position: BusPosition | null): void {
    if (!this.map) {
      return;
    }

    if (!position) {
      this.bus?.remove();
      this.bus = null;
      return;
    }

    const latLng: L.LatLngTuple = [position.latitude, position.longitude];
    if (this.bus) {
      this.bus.setLatLng(latLng);
    } else {
      const icon = L.divIcon({
        className: 'driver-bus',
        html: '<span aria-hidden="true">🚌</span>',
        iconSize: [36, 36],
        iconAnchor: [18, 18],
      });
      this.bus = L.marker(latLng, { icon, title: 'Tu autobús', zIndexOffset: 1000 }).addTo(
        this.map,
      );
    }
  }

  destroy(): void {
    this.map?.remove();
    this.map = null;
    this.element = null;
    this.routeLayer = null;
    this.routeKey = null;
    this.stopMarkers.clear();
    this.bus = null;
  }
}

function stopIcon(order: number, pending: number): L.DivIcon {
  const badge = pending > 0 ? `<span class="driver-stop__count">${pending}</span>` : '';
  return L.divIcon({
    className: pending > 0 ? 'driver-stop driver-stop--pending' : 'driver-stop',
    html: `<span class="driver-stop__order">${order}</span>${badge}`,
    iconSize: [28, 28],
    iconAnchor: [14, 14],
  });
}

/** Ficha de la parada (HTML escapado): hora prevista y a quién se recoge (spec 027, CA-3). */
export function stopPopup(stop: RouteStop, names: string[]): string {
  const time = stop.scheduledTime ? ` · ${stop.scheduledTime.slice(0, 5)}` : '';
  const title = `<strong>${stop.order}. ${escapeHtml(stop.name)}</strong>${time}`;
  if (names.length === 0) {
    return title;
  }
  return `${title}<br>Recoger: ${names.map(escapeHtml).join(', ')}`;
}

function escapeHtml(text: string): string {
  return text.replace(
    /[&<>"']/g,
    (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!,
  );
}
