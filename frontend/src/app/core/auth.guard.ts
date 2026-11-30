import { CanActivateFn } from '@angular/router';

/** Exige sesión y, si la ruta declara data.roles, uno de esos roles (spec 012, CA-1 y CA-12). */
export const authGuard: CanActivateFn = () => {
  throw new Error('No implementado');
};

/** /login y /registro: con sesión abierta lleva a la página de inicio del rol (CA-16). */
export const guestGuard: CanActivateFn = () => {
  throw new Error('No implementado');
};

/** Ruta vacía: página de inicio del rol o /login. */
export const homeGuard: CanActivateFn = () => {
  throw new Error('No implementado');
};
