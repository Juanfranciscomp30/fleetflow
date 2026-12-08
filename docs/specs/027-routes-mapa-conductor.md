# Spec 027 · Mapa de la ruta en la pantalla del conductor

- **Estado:** Implementada
- **Módulo:** Routes, Frontend
- **Rama:** feature/routes-mapa-conductor
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/CurrentTripTests.cs`, `frontend/src/app/routes/driver/driver-page.map.spec.ts`

## Contexto

En la pantalla **Mi ruta** (spec 015) el conductor solo veía una lista de pasajeros: no tenía mapa ni veía
por dónde va el autobús. Juanfran lo pidió el 08/12/2026: *el conductor debe ver su ruta y qué personas recoge, en tiempo real*.

La oficina ya ve la posición por SignalR (spec 007), pero el hub está reservado a la oficina porque emite
las posiciones de todas las rutas de la empresa. Para el conductor se usa la API del viaje en curso,
que ya tiene permiso y filtra por conductor, y se consulta cada pocos segundos.

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/routes/{routeId}/trips/current | conductor asignado, oficina | Ahora también devuelve `latitude`, `longitude`, `positionAt` y `positionSource` (null hasta la primera posición) |

## Criterios de aceptación

**CA-1. El viaje en curso trae la última posición**
- Dado un viaje en curso con una posición registrada (simulador o GPS del móvil)
- Cuando el conductor pide el viaje en curso de su ruta
- Entonces la respuesta incluye la latitud, la longitud, la hora y el origen de esa posición; sin posición, son null

**CA-2. Mapa con las paradas de la ruta**
- Dada una ruta elegida en Mi ruta
- Cuando se muestra la pantalla
- Entonces aparece un mapa con las paradas en orden unidas por la línea de la ruta, haya o no viaje en curso

**CA-3. Quién se recoge en cada parada**
- Dado un viaje en curso
- Cuando se pinta el mapa
- Entonces cada parada indica cuántos pasajeros quedan por recoger en ella y sus nombres

**CA-4. Autobús en el mapa**
- Dado un viaje en curso con posición
- Cuando se pinta el mapa
- Entonces aparece el autobús en esa posición; sin posición o sin viaje, no aparece

**CA-5. Tiempo real**
- Dado un viaje en curso y conexión
- Cuando pasan 10 segundos
- Entonces la pantalla vuelve a pedir el viaje y actualiza la posición del autobús y el estado de los pasajeros sin recargar la página
- Y no lo pide sin conexión ni mientras hay una acción del conductor en marcha; si el viaje ya no está en curso (lo finalizó la oficina), la pantalla pasa a "No hay ningún viaje en curso"

## Fuera de alcance

- Abrir el hub SignalR a los conductores (filtrar posiciones por ruta en el servidor).
- Ver los pasajeros de la ruta antes de iniciar el viaje.
