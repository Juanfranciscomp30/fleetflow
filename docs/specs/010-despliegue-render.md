# Spec 010 · Despliegue gratuito en Render

- **Estado:** Implementada
- **Módulo:** Host (FleetFlow.Api) e infraestructura
- **Rama:** feature/despliegue-render
- **Tests:** `tests/FleetFlow.Api.Tests`

## Contexto

Angel Arcos (ITEXON) tiene que poder probar FleetFlow desde un enlace, sin instalar nada. Se despliega en el plan gratuito de Render con un único servicio web: la misma imagen Docker sirve la API y el frontend Angular, así no hay CORS ni dos despliegues que mantener.

Render inyecta las conexiones como URL (`DATABASE_URL=postgresql://usuario:clave@host:puerto/bd`, `REDIS_URL=redis://host:puerto`), pero los clientes de .NET esperan su propio formato (`Host=...;Username=...` y `host:puerto,password=...`). La API las convierte al arrancar.

## Modelo y despliegue

| Pieza | Render (plan free) | Configuración |
|---|---|---|
| `fleetflow` | Web service, runtime Docker | `Dockerfile` de la raíz; sonda `/alive` |
| `fleetflow-db` | PostgreSQL | `DATABASE_URL` → `ConnectionStrings:fleetflowdb` |
| `fleetflow-redis` | Key Value | `REDIS_URL` → `ConnectionStrings:redis` |
| Clave JWT | Variable generada por Render | `Jwt__SigningKey` (`generateValue: true`) |

Todo está declarado en `render.yaml` (Blueprint). La conversión vive en `src/FleetFlow.Api/Hosting/RenderConnectionStrings.cs` y el servido del frontend en `src/FleetFlow.Api/Hosting/FrontendHosting.cs`.

Rutas del host después del cambio:

| Ruta | Respuesta |
|---|---|
| `/api/...` existente | El endpoint del módulo |
| `/api/...` inexistente | `404`, nunca `index.html` |
| `/health`, `/alive` | Sondas de salud |
| Fichero estático (`/main-XXXX.js`) | El fichero de `wwwroot` |
| Cualquier otra ruta (`/`, `/flota`) | `wwwroot/index.html` (rutas de Angular) |

## Criterios de aceptación

**CA-1. DATABASE_URL de Render a cadena Npgsql**
- Dado `DATABASE_URL=postgresql://fleetflow:p%40ss%3Aw0rd@dpg-abc123-a.frankfurt-postgres.render.com:5433/fleetflowdb`
- Cuando se convierte
- Entonces la cadena Npgsql tiene host `dpg-abc123-a.frankfurt-postgres.render.com`, puerto `5433`, base de datos `fleetflowdb`, usuario `fleetflow` y contraseña `p@ss:w0rd` (decodificada). Sin puerto en la URL, el puerto es `5432`.

**CA-2. Solo se aplica si no hay cadena configurada**
- Dado que `ConnectionStrings:fleetflowdb` ya tiene valor (Aspire, docker compose o tests)
- Cuando también existe `DATABASE_URL`
- Entonces la cadena existente no cambia. Sin cadena previa, se aplican `DATABASE_URL` y `REDIS_URL`.

**CA-3. REDIS_URL de Render a cadena StackExchange.Redis**
- Dado `REDIS_URL=redis://red-abc123:6379`
- Cuando se convierte
- Entonces el resultado es `red-abc123:6379,abortConnect=false`
- Y con `rediss://default:s3cr%2Bt@host:6379` se activa `ssl`, usuario `default` y contraseña `s3cr+t`.

**CA-4. URL no válida falla al arrancar con un mensaje claro**
- Dado un valor de `DATABASE_URL` que no es una URL `postgres://` o `postgresql://` con base de datos
- Cuando arranca la API
- Entonces falla con `InvalidOperationException` cuyo mensaje nombra `DATABASE_URL`.

**CA-5. La raíz sirve el frontend**
- Dado un `wwwroot` con el `index.html` de Angular
- Cuando pido `GET /`
- Entonces recibo `200` con ese HTML.

**CA-6. Las rutas de Angular sirven index.html**
- Dado el mismo `wwwroot`
- Cuando pido `GET /flota` (ruta que solo existe en Angular)
- Entonces recibo `200` con el `index.html`, para que funcione recargar la página.

**CA-7. Una ruta de API inexistente no devuelve HTML**
- Dado el mismo `wwwroot`
- Cuando pido `GET /api/no-existe`
- Entonces recibo `404` y el cuerpo no es HTML.

**CA-8. Las sondas de salud no las captura el frontend**
- Cuando pido `GET /alive`
- Entonces recibo `200` con `Healthy`.

**CA-9. La imagen Docker incluye el frontend** (lo comprueba el job `docker` del CI)
- Cuando se construye la imagen
- Entonces el build de producción de Angular queda en `/app/wwwroot`.

## Cómo desplegar (una vez, unos 10 minutos)

1. En Render: **New → Blueprint**, elegir el repositorio `fleetflow` y aceptar `render.yaml`.
2. Esperar al primer despliegue (unos 5 minutos) y abrir la URL `https://fleetflow-XXXX.onrender.com`.
3. Cada push a `main` vuelve a desplegar solo.

Limitaciones del plan gratuito: el servicio se duerme tras 15 minutos sin uso y tarda unos 50 segundos en despertar. La base de datos gratuita caduca a los 30 días de crearla, así que conviene crearla a partir del 10/12 para que dure toda la ventana de la demo (15-22/12).

## Fuera de alcance

- Dominio propio y HTTPS propio (Render ya da HTTPS en `onrender.com`).
- Hangfire en un worker aparte: en el MVP corre dentro del mismo servicio.
- Copias de seguridad de la base de datos.
