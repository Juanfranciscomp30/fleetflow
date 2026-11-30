# FleetFlow · frontend (Angular)

Interfaz web de FleetFlow. Pantallas: **Iniciar sesión** (`/login`) y **Registrar empresa** (`/registro`) (spec 012), **Flota** (`/flota`, spec 002),
**Incidencias** (`/incidencias`, spec 005) y **Facturas** (`/facturas`, spec 004).

```powershell
npm ci
npm start        # http://localhost:4200, /api se redirige a la API en http://localhost:8080 (proxy.conf.json)
npm test         # tests unitarios (Vitest)
npm run build
```

## Sesión (spec 012)

- Sin sesión, cualquier pantalla lleva a `/login?returnUrl=...`; tras entrar se vuelve a ella.
- `/registro` da de alta una empresa con su administrador y entra directamente.
- La sesión (JWT, caducidad y perfil de `/api/me`) se guarda en `localStorage` (`fleetflow.session`).
  Al caducar el token (60 min) o ante cualquier `401` de la API, se cierra y se vuelve a `/login` con un aviso.
- Menú según rol: Admin y Office ven Flota, Incidencias y Facturas; Driver solo Incidencias.
- Código en `src/app/core` (`AuthService`, `authGuard`, `authInterceptor`) y `src/app/auth` (pantallas).
