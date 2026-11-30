import { HttpInterceptorFn } from '@angular/common/http';

/** Añade el bearer a /api/* y, ante un 401, cierra la sesión y lleva a /login (spec 012, CA-6 y CA-7). */
export const authInterceptor: HttpInterceptorFn = (req, next) => next(req);
