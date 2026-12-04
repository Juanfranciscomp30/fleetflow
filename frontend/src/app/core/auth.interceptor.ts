import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService, LOGIN_URL, REGISTER_URL } from './auth.service';

/** Añade el bearer a /api/* y, ante un 401, cierra la sesión y lleva a /login (spec 012, CA-6 y CA-7). */
export const authInterceptor: HttpInterceptorFn = (req, next) => {
  if (!req.url.startsWith('/api/') || isAnonymous(req.url)) {
    return next(req);
  }

  const auth = inject(AuthService);
  const router = inject(Router);
  const token = auth.session()?.accessToken;
  const authorized =
    token && !req.headers.has('Authorization')
      ? req.clone({ setHeaders: { Authorization: `Bearer ${token}` } })
      : req;

  return next(authorized).pipe(
    catchError((err: unknown) => {
      // Solo si sigue abierta la sesión con la que salió la petición: con varias llamadas en paralelo
      // la primera ya la cierra, y un 401 tardío de un token anterior no cierra una sesión nueva.
      if (
        err instanceof HttpErrorResponse &&
        err.status === 401 &&
        token &&
        auth.session()?.accessToken === token
      ) {
        auth.expire(router.url);
      }
      return throwError(() => err);
    }),
  );
};

/** Login y registro: no llevan bearer y su 401 son credenciales erróneas, no una sesión caducada. */
function isAnonymous(url: string): boolean {
  const path = url.split('?')[0];
  // Spec 021: la página de la familia es pública; nunca se le manda el JWT de quien tenga sesión abierta.
  return path === LOGIN_URL || path === REGISTER_URL || path.startsWith('/api/public/');
}
