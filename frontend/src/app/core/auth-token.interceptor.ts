import { HttpInterceptorFn } from '@angular/common/http';

/** Clave de localStorage con el JWT. Provisional hasta que exista la pantalla de login (spec de Tenants). */
export const AUTH_TOKEN_KEY = 'fleetflow.token';

/** Añade "Authorization: Bearer <token>" a las llamadas a la API si hay token guardado. */
export const authTokenInterceptor: HttpInterceptorFn = (req, next) => {
  const token = readToken();
  if (!token || !req.url.startsWith('/api/')) {
    return next(req);
  }

  return next(req.clone({ setHeaders: { Authorization: `Bearer ${token}` } }));
};

function readToken(): string | null {
  try {
    return localStorage.getItem(AUTH_TOKEN_KEY);
  } catch {
    return null;
  }
}
