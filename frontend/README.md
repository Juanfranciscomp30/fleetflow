# FleetFlow · frontend (Angular)

Interfaz web de FleetFlow. De momento incluye la pantalla **Flota** (`/flota`, spec 002).

```powershell
npm ci
npm start        # http://localhost:4200, /api se redirige a la API en http://localhost:8080 (proxy.conf.json)
npm test         # tests unitarios (Vitest)
npm run build
```

La API exige un JWT con rol `admin` u `oficina` y claim `tenant_id`. Hasta que exista la pantalla de login,
guarda un token en el navegador desde la consola: `localStorage.setItem('fleetflow.token', '<jwt>')`.
