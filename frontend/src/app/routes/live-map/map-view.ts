import { Injectable } from '@angular/core';
import * as L from 'leaflet';
import { RouteStop, VehicleMarker } from './tracking.models';

/** Centro inicial: Madrid. Se ajusta a los viajes en cuanto hay alguno. */
const DEFAULT_CENTER: L.LatLngTuple = [40.4168, -3.7038];

/**
 * Envoltorio de Leaflet + OpenStreetMap. La página solo habla con esta clase,
 * así los tests del componente no necesitan un mapa real (jsdom no lo pinta).
 */
@Injectable()
export class MapView {
  private map: L.Map | null = null;
  private readonly vehicles = new Map<string, L.Marker>();
  private readonly routeLayers = new Map<string, L.LayerGroup>();
  private fitted = false;

  init(element: HTMLElement): void {
    this.map = L.map(element).setView(DEFAULT_CENTER, 13);
    L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution:
        '&copy; colaboradores de <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
    }).addTo(this.map);
  }

  upsertVehicle(vehicle: VehicleMarker): void {
    if (!this.map) {
      return;
    }

    const position: L.LatLngTuple = [vehicle.latitude, vehicle.longitude];
    const label = vehicleLabel(vehicle);
    const popup = vehiclePopup(vehicle);
    const existing = this.vehicles.get(vehicle.tripId);
    if (existing) {
      existing.setLatLng(position).setPopupContent(popup);
      existing.setIcon(vehicleIcon(label));
      return;
    }

    const marker = L.marker(position, { icon: vehicleIcon(label), zIndexOffset: 1000 })
      .bindPopup(popup)
      .addTo(this.map);
    this.vehicles.set(vehicle.tripId, marker);
    if (!this.fitted) {
      this.fitted = true;
      this.map.setView(position, 14);
    }
  }

  removeVehicle(tripId: string): void {
    this.vehicles.get(tripId)?.remove();
    this.vehicles.delete(tripId);
  }

  drawRoute(routeId: string, stops: RouteStop[]): void {
    if (!this.map || this.routeLayers.has(routeId)) {
      return;
    }

    const points = stops.map((s) => [s.latitude, s.longitude] as L.LatLngTuple);
    const layer = L.layerGroup([
      L.polyline(points, { color: '#2563eb', weight: 4, opacity: 0.6 }),
      ...stops.map((s) =>
        L.circleMarker([s.latitude, s.longitude], {
          radius: 6,
          color: '#1e3a8a',
          fillColor: '#fff',
          fillOpacity: 1,
        }).bindTooltip(stopLabel(s)),
      ),
    ]).addTo(this.map);
    this.routeLayers.set(routeId, layer);
  }

  removeRoute(routeId: string): void {
    this.routeLayers.get(routeId)?.remove();
    this.routeLayers.delete(routeId);
  }

  destroy(): void {
    this.map?.remove();
    this.map = null;
    this.vehicles.clear();
    this.routeLayers.clear();
  }
}

/** HTML del tooltip de una parada: Leaflet lo inserta como HTML, así que el nombre se escapa. */
export function stopLabel(s: RouteStop): string {
  return `${s.order}. ${escapeHtml(s.name)}${s.scheduledTime ? ` (${s.scheduledTime.slice(0, 5)})` : ''}`;
}

function vehicleIcon(label: string): L.DivIcon {
  return L.divIcon({
    className: 'ff-vehicle',
    html: `<span class="ff-vehicle__bus" aria-hidden="true">🚌</span><span class="ff-vehicle__label">${label}</span>`,
    iconSize: [28, 28],
    iconAnchor: [14, 14],
  });
}

function escapeHtml(text: string): string {
  return text.replace(
    /[&<>"']/g,
    (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c]!,
  );
}

/** Etiqueta del marcador (HTML escapado). Con posición del móvil lo indica (spec 020, CA-13). */
export function vehicleLabel(vehicle: VehicleMarker): string {
  const label = `${escapeHtml(vehicle.routeName)} · ${vehicle.passengersOnBoard} a bordo`;
  return vehicle.source === 'Device' ? `${label} · GPS del móvil` : label;
}

/** Ficha del marcador (HTML escapado): siguiente parada si se conoce y el origen de la posición (spec 020, CA-13). */
export function vehiclePopup(vehicle: VehicleMarker): string {
  const base = `${escapeHtml(vehicle.routeName)} · ${vehicle.passengersOnBoard} a bordo`;
  const next =
    vehicle.nextStopName === undefined
      ? base
      : vehicle.nextStopName
        ? `${base}<br>Siguiente: ${escapeHtml(vehicle.nextStopName)}`
        : `${base}<br>Fin de ruta`;
  return vehicle.source === 'Device' ? `${next}<br>GPS del móvil` : next;
}
