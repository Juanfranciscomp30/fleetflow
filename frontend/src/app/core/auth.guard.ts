import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { homeFor, Role } from './session';

/** Exige sesión y, si la ruta declara data.roles, uno de esos roles (spec 012, CA-1 y CA-12). */
export const authGuard: CanActivateFn = (route, state) => {
  const router = inject(Router);
  const auth = inject(AuthService);
  const hadSession = auth.session() !== null;
  const user = auth.validUser();
  if (!user) {
    // Si había sesión y validUser la ha descartado, es que caducó (p. ej. con el portátil suspendido).
    const queryParams = hadSession
      ? { returnUrl: state.url, expired: '1' }
      : { returnUrl: state.url };
    return router.createUrlTree(['/login'], { queryParams });
  }

  const roles = route.data['roles'] as Role[] | undefined;
  return !roles || roles.includes(user.role) ? true : router.parseUrl(homeFor(user.role));
};

/** /login y /registro: con sesión abierta lleva a la página de inicio del rol (CA-16). */
export const guestGuard: CanActivateFn = () => {
  const user = inject(AuthService).validUser();
  return user ? inject(Router).parseUrl(homeFor(user.role)) : true;
};

/** Ruta vacía: página de inicio del rol o /login. */
export const homeGuard: CanActivateFn = () => {
  const user = inject(AuthService).validUser();
  return inject(Router).parseUrl(user ? homeFor(user.role) : '/login');
};
