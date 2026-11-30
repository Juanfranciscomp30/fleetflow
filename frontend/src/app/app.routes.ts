import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'flota' },
  {
    path: 'flota',
    title: 'Flota · FleetFlow',
    loadComponent: () => import('./fleet/vehicles/vehicles-page').then((m) => m.VehiclesPage),
  },
  {
    path: 'mapa',
    title: 'Mapa · FleetFlow',
    loadComponent: () => import('./routes/live-map/live-map-page').then((m) => m.LiveMapPage),
  },
];
