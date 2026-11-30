import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'flota' },
  {
    path: 'flota',
    title: 'Flota · FleetFlow',
    loadComponent: () => import('./fleet/vehicles/vehicles-page').then((m) => m.VehiclesPage),
  },
  {
    path: 'incidencias',
    title: 'Incidencias · FleetFlow',
    loadComponent: () => import('./incidents/incidents-page').then((m) => m.IncidentsPage),
  },
  {
    path: 'facturas',
    title: 'Facturas · FleetFlow',
    loadComponent: () => import('./billing/invoices/invoices-page').then((m) => m.InvoicesPage),
  },
];
