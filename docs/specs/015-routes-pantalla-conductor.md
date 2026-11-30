# Spec 015 · Pantalla del conductor: mi ruta, viaje y subidas/bajadas

- **Estado:** Implementada
- **Módulo:** Routes (+ frontend)
- **Rama:** feature/routes-conductor
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/CurrentTripTests.cs` (CA-1, CA-2), `frontend/src/app/routes/driver/*.spec.ts` (CA-3 a CA-7) y `frontend/src/app/core/auth.guard.spec.ts` (CA-7, acceso por rol)

## Contexto

La API de viajes (spec 006) ya permite al conductor iniciar un viaje, registrar quién sube y baja y finalizarlo, pero no
hay pantalla para hacerlo. El conductor necesita, desde el móvil, una pantalla sencilla con su ruta asignada, un botón
para iniciar el viaje y la lista de pasajeros por parada con botones grandes de "Sube" y "Baja". Con ella, la oficina ve
en el Mapa en vivo (spec 007) cuántos pasajeros van a bordo mientras el conductor trabaja.

Roles: la pantalla es solo del **Driver** (Admin y Office operan los viajes desde el Mapa en vivo, spec 007). El endpoint del viaje en curso admite también Admin y Office.

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/routes/{routeId}/trips/current | Admin, Office, Driver | Viaje en curso de la ruta (`TripDto`) o 404 si no hay ninguno |
| GET | /api/routes/mine | Driver | (spec 006) rutas asignadas al conductor |
| POST | /api/routes/{routeId}/trips · /api/routes/trips/{id}/boardings · /api/routes/trips/{id}/finish | Admin, Office, Driver | (spec 006) |

Un conductor solo ve el viaje en curso de las rutas que tiene asignadas; para cualquier otra, 404 (igual que en la spec 006).

Pantalla **Mi ruta** (`/conductor`) en el menú del Driver, antes de Incidencias.

## Criterios de aceptación

**CA-1. Viaje en curso de una ruta**
- Dada una ruta de A con conductor C y un viaje en curso
- Cuando C pide `/api/routes/{id}/trips/current`
- Entonces recibe 200 con el viaje y sus pasajeros; si la ruta no tiene viaje en curso, 404

**CA-2. Aislamiento**
- Un conductor al que no está asignada la ruta, o un usuario de la empresa B, recibe 404; sin autenticar, 401

**CA-3. Mis rutas**
- Dado un conductor con rutas asignadas
- Cuando abre **Mi ruta**
- Entonces ve sus rutas con el número de paradas; si no tiene ninguna, un estado vacío que lo explica

**CA-4. Iniciar viaje**
- Dada una ruta sin viaje en curso
- Cuando el conductor pulsa "Iniciar viaje"
- Entonces se llama a `POST /api/routes/{id}/trips` y aparece la lista de pasajeros por parada, todos pendientes
- Y si la ruta ya tenía un viaje en curso, se muestra ese viaje en lugar del botón
- Y mientras se consulta el viaje en curso no se muestra el botón; si al iniciar la API responde 409 (otro lo inició), se muestra ese viaje
- Y si el conductor cambia de ruta, una respuesta tardía de la anterior no se mezcla con la nueva
- Y si falla la consulta del viaje en curso, se ofrece "Reintentar" en lugar de "Iniciar viaje"

**CA-5. Subidas y bajadas**
- Dado un viaje en curso
- Cuando el conductor pulsa "Sube" en un pasajero pendiente o "Baja" en uno a bordo
- Entonces se llama a `POST .../boardings` y la lista y el contador de pasajeros a bordo se actualizan
- Y un pasajero que ya bajó no muestra botones

**CA-6. Finalizar**
- Cuando el conductor pulsa "Finalizar viaje" se llama a `POST .../finish` y la pantalla vuelve al botón "Iniciar viaje"
- Y si al registrar o finalizar la API responde 404 o 409 (la oficina ya lo finalizó o reasignó la ruta), la pantalla vuelve a consultar el viaje en curso
- Y si responde 404, vuelve a pedir sus rutas: si la ruta ya no es suya, desaparece y no se ofrece "Iniciar viaje"; si el conductor elige otra ruta mientras tanto, esa respuesta se descarta, y si falla, se quita el viaje y se ofrece "Reintentar"
- Y mientras vuelve a consultar, los botones del viaje están desactivados

**CA-7. Menú y errores**
- El menú del Driver muestra "Mi ruta" e "Incidencias"
- Admin u Office que abren `/conductor` vuelven a su página de inicio
- Si la API responde con error (por ejemplo 409), se muestra el mensaje sin perder la lista

## Cambio en la spec 012

El menú del Driver de la spec 012 (CA-11) mostraba solo "Incidencias"; con esta pantalla muestra también "Mi ruta". Se actualizan ese criterio y su test.

## Fuera de alcance

- GPS real desde el móvil (el simulador de la spec 007 sigue moviendo el vehículo).
- Avisos a las familias al subir o bajar (Fase 3).
- Modo sin conexión.
