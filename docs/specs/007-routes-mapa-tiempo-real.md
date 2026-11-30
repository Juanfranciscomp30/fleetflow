# Spec 007 · GPS simulado y mapa de viajes en tiempo real

- **Estado:** Implementada
- **Módulo:** Routes (+ host y frontend)
- **Rama:** feature/routes-gps-tiempo-real (API) y feature/routes-mapa-vivo (Angular)
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/TrackingTests.cs` (CA-1 a CA-6) y `frontend/src/app/routes/live-map/*.spec.ts` (CA-7, CA-8)

## Contexto

La oficina quiere ver en un mapa dónde está cada vehículo que hace un viaje en curso y cuántos pasajeros lleva,
sin recargar la página. Aún no hay dispositivos GPS reales: un **simulador** mueve cada viaje en curso por las paradas
de su ruta y publica las posiciones por **SignalR**. Con varias instancias de la API, el **backplane de Redis** hace que
cada posición llegue a todos los clientes conectados, estén en la instancia que estén. El mapa usa **Leaflet + OpenStreetMap** (gratis).

Roles: **Admin** y **Office** ven el mapa de su empresa. Nunca se reciben posiciones de otra empresa.

## Modelo y endpoints

| Tipo | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/routes/trips/active | Admin, Office | (spec 006) ahora incluye la última posición conocida de cada viaje |
| Hub SignalR | /hubs/tracking | Admin, Office | Envía `PositionUpdated(TripPositionDto)` solo a los usuarios de la empresa del viaje |

**Trip** gana `LastLatitude`, `LastLongitude`, `LastPositionAt` (null hasta la primera posición).

**Simulador** (`BackgroundService`): cada `Routes:Simulation:IntervalSeconds` (3 s por defecto) calcula, para cada viaje en curso de cualquier empresa,
la posición a lo largo de las paradas en orden (línea recta entre paradas, distancia por Haversine) a `Routes:Simulation:SpeedKmh` (40 km/h
por defecto) desde `StartedAt`. Al llegar a la última parada se queda en ella. Se desactiva con `Routes:Simulation:Enabled = false`; sin ese valor, no corre en el entorno `Testing`
(los tests lo desactivan y lanzan cada paso a mano).

**TripPositionDto**: `TripId`, `RouteId`, `RouteName`, `VehicleId`, `Latitude`, `Longitude`, `At`, `PassengersOnBoard`, `NextStopName` (null al final).

**Redis**: si existe la cadena de conexión `redis`, SignalR usa `AddStackExchangeRedis` como backplane.

**JWT en el hub**: el navegador no puede mandar la cabecera `Authorization` por WebSocket, así que el frontend envía el token en
`?access_token=`. El JWT de Tenants debe leerlo en `OnMessageReceived` para las rutas que empiezan por `/hubs` (`HubAccessToken`).

## Criterios de aceptación

**CA-1. Posición al iniciar**
- Dado un viaje recién iniciado
- Cuando el simulador da un paso en el mismo instante del inicio
- Entonces la posición del viaje es la de la primera parada y la siguiente parada es la segunda

**CA-2. Avance por las paradas**
- Dada una ruta de dos paradas separadas ~1 km y un viaje en curso a 40 km/h
- Cuando el simulador da un paso a mitad del tiempo de recorrido
- Entonces el vehículo está aproximadamente en el punto medio (±50 m)
- Y pasado el tiempo total está en la última parada, sin siguiente parada

**CA-3. Viajes en curso con posición**
- Dado un viaje con posición simulada
- Cuando la oficina pide `/api/routes/trips/active`
- Entonces cada viaje incluye `latitude`, `longitude` y `positionAt`

**CA-4. Solo viajes en curso**
- Dado un viaje finalizado
- Cuando el simulador da un paso
- Entonces su posición no cambia y no se publica nada para él

**CA-5. Tiempo real por SignalR, aislado por empresa**
- Dados un usuario de oficina de A y otro de B conectados a `/hubs/tracking`
- Cuando el simulador mueve un viaje de A
- Entonces el usuario de A recibe `PositionUpdated` con la posición y los pasajeros a bordo, y el de B no recibe nada
- Y si falla la publicación de una empresa, las demás siguen recibiendo sus posiciones
- Y con varias instancias de la API solo una ejecuta el simulador (bloqueo en PostgreSQL), para no duplicar posiciones

**CA-6. Seguridad del hub**
- Un usuario sin autenticar, un Driver o un usuario sin empresa no pueden conectarse a `/hubs/tracking`
- Y al caducar el JWT, el servidor cierra la conexión del hub
- Y como el navegador no puede enviar cabeceras por WebSocket, el JWT se acepta en `?access_token=`, pero solo en las rutas `/hubs`

**CA-7. Mapa en Angular**
- Dado un usuario de oficina en la pantalla **Mapa**
- Cuando se carga, entonces pide los viajes en curso y pinta un marcador por viaje con nombre de ruta y pasajeros a bordo
- Y cuando llega `PositionUpdated`, mueve el marcador de ese viaje (o lo crea si es nuevo) sin recargar
- Y la ruta de cada viaje se pide a la API una sola vez, no en cada posición (si falla, se reintenta en la siguiente recarga); los nombres de las paradas se muestran como texto, nunca como HTML
- Y si aún no se conoce la siguiente parada (viaje cargado por la API), el marcador no dice "Fin de ruta", y al recargar se conserva la que llegó por SignalR
- Y cada 30 s se recargan los viajes en curso: los que finaliza otro usuario desaparecen, con su marcador y su ruta, y las posiciones tardías de un viaje finalizado se ignoran
- Y si una recarga más antigua responde tarde, no pisa a la más reciente ni quita un viaje que llegó por SignalR después de pedirla, ni retrasa su posición o sus pasajeros
- Y "En directo" refleja el estado real de la conexión; mientras conecta o se reconecta dice "Conectando…", y si se cierra, se muestra "Sin conexión" con un botón "Reconectar". Al reconectarse (sola o con el botón) se recargan los viajes en curso

**CA-8. Iniciar y finalizar viajes desde el mapa**
- Dado el listado de rutas de la empresa en el panel lateral
- Cuando la oficina pulsa "Iniciar viaje" o "Finalizar"
- Entonces se llama a `POST /api/routes/{id}/trips` o `POST /api/routes/trips/{id}/finish` y el panel se actualiza
- Y mientras una ruta espera respuesta solo se desactiva su botón; terminar otra acción no lo reactiva
- Y tras una acción correcta el botón sigue desactivado hasta que la recarga trae el estado nuevo; un viaje finalizado desaparece aunque llegue otra posición suya antes de recargar
- Y un 401/403 al operar dice que no tienes permiso para iniciar o finalizar viajes (no "para ver el mapa")
- Y si la API responde con error (por ejemplo 409), se muestra el mensaje y se recarga el panel; las recargas periódicas no lo borran

## Fuera de alcance

- GPS real desde el móvil del conductor y trazado por carretera (OSRM): el simulador va en línea recta.
- Histórico de posiciones (solo se guarda la última).
- Pantalla de alta de rutas con el mapa y app del conductor para marcar subidas/bajadas (specs propias).
