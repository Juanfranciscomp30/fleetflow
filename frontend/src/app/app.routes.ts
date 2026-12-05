import { Routes } from '@angular/router';
import { authGuard, guestGuard, homeGuard } from './core/auth.guard';
import { Role } from './core/session';

/** Roles que pueden abrir cada pantalla; coinciden con las políticas del backend (spec 012). */
const OFFICE: Role[] = ['Admin', 'Office'];
const EVERYONE: Role[] = ['Admin', 'Office', 'Driver'];

export const routes: Routes = [
  { path: '', pathMatch: 'full', canActivate: [homeGuard], children: [] },
  {
    path: 'login',
    title: 'Iniciar sesión · FleetFlow',
    canActivate: [guestGuard],
    loadComponent: () => import('./auth/login/login-page').then((m) => m.LoginPage),
  },
  {
    path: 'registro',
    title: 'Registrar empresa · FleetFlow',
    canActivate: [guestGuard],
    loadComponent: () => import('./auth/register/register-page').then((m) => m.RegisterPage),
  },
  {
    path: 'inicio',
    title: 'Inicio · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () => import('./home/home-page').then((m) => m.HomePage),
  },
  {
    path: 'flota',
    title: 'Flota · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () => import('./fleet/vehicles/vehicles-page').then((m) => m.VehiclesPage),
  },
  {
    path: 'rutas',
    title: 'Rutas · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () => import('./routes/routes-list/routes-page').then((m) => m.RoutesPage),
  },
  {
    path: 'rutas/nueva',
    title: 'Nueva ruta · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () =>
      import('./routes/routes-list/route-editor-page').then((m) => m.RouteEditorPage),
  },
  {
    path: 'rutas/:id',
    title: 'Ruta · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () =>
      import('./routes/routes-list/route-editor-page').then((m) => m.RouteEditorPage),
  },
  {
    path: 'incidencias',
    title: 'Incidencias · FleetFlow',
    canActivate: [authGuard],
    data: { roles: EVERYONE },
    loadComponent: () => import('./incidents/incidents-page').then((m) => m.IncidentsPage),
  },
  {
    // Sección Facturas con pestañas: facturas y presupuestos (spec 024).
    path: 'facturas',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () => import('./billing/billing-section').then((m) => m.BillingSection),
    children: [
      {
        path: '',
        title: 'Facturas · FleetFlow',
        loadComponent: () => import('./billing/invoices/invoices-page').then((m) => m.InvoicesPage),
      },
      {
        path: 'presupuestos',
        title: 'Presupuestos · FleetFlow',
        loadComponent: () => import('./billing/quotes/quotes-page').then((m) => m.QuotesPage),
      },
    ],
  },
  {
    path: 'mapa',
    title: 'Mapa · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () => import('./routes/live-map/live-map-page').then((m) => m.LiveMapPage),
  },
  {
    path: 'conductor',
    title: 'Mi ruta · FleetFlow',
    canActivate: [authGuard],
    data: { roles: ['Driver'] },
    loadComponent: () => import('./routes/driver/driver-page').then((m) => m.DriverPage),
  },
  {
    path: 'clientes',
    title: 'Clientes · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () => import('./billing/customers/customers-page').then((m) => m.CustomersPage),
  },
  {
    path: 'datos-fiscales',
    title: 'Datos fiscales · FleetFlow',
    canActivate: [authGuard],
    data: { roles: OFFICE },
    loadComponent: () => import('./billing/profile/profile-page').then((m) => m.ProfilePage),
  },
  {
    // Página pública para familias (spec 021): sin login, el token del enlace es la credencial.
    path: 'seguimiento/:token',
    title: 'Seguimiento del autobús · FleetFlow',
    loadComponent: () =>
      import('./routes/family-tracking/family-tracking-page').then((m) => m.FamilyTrackingPage),
  },
  { path: '**', redirectTo: '' },
];
