# Spec 021 · Enlace de seguimiento para familias

- **Estado:** Implementada (PR #29)
- **Módulo:** Routes, Notifications, Frontend
- **Rama:** feature/routes-seguimiento-familias
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/FamilyTrackingTests.cs`, `frontend/src/app/routes/family-tracking/family-tracking-page.spec.ts` y `route-editor-page.spec.ts` (CA12_spec021)

## Contexto

La queja número uno del transporte escolar es de las familias: no saben dónde está el autobús y llaman a la oficina.
Las apps del mercado (Here Comes The Bus, Zonar MyView) reducen cerca de un 25 % esas llamadas, pero obligan a instalar
una app y a crear una cuenta, y fallan cuando el GPS no es fiable (ver el estudio de mercado del 04/12/2026).

FleetFlow ya tiene pasajeros por parada, viajes con subidas y bajadas (spec 006) y el mapa en vivo (specs 007 y 020).
Esta spec da a cada pasajero un **enlace privado** que la oficina comparte con su familia: sin app, sin contraseña.
Al abrirlo, la familia ve si el viaje ha empezado, la hora estimada de llegada a su parada, el autobús en el mapa
cuando está cerca, y si el niño ha subido o bajado.

Roles: Admin y Office generan y revocan enlaces. La familia no tiene usuario (el rol `Family` sigue fuera del MVP).

## Suposiciones (decididas sin esperar; revisables)

| Tema | Decisión | Motivo |
|---|---|---|
| Acceso de la familia | Enlace con token aleatorio de 32 bytes (base64url), sin login | Cero fricción; el rol `Family` queda para después |
| Guardado del token | Solo su hash SHA-256 en BD; el token se ve una vez al generarlo | Si se filtra la BD, los enlaces no sirven |
| Caducidad | Sin caducidad; la oficina lo revoca o lo regenera | Un curso escolar entero con el mismo enlace |
| Privacidad | La posición del autobús solo se envía si está a menos de 2 km de la parada del pasajero | Lo que hacen los mejores del mercado; no se sigue al bus por toda la ciudad |
| Hora estimada (ETA) | Distancia en línea recta por las paradas pendientes / 25 km/h, redondeada a minutos | Sin servicios externos; honesta y fácil de probar |
| Datos viejos | Si la última posición tiene más de 2 minutos, no hay ETA y se muestra "Sin señal del autobús" | No mentir: el mayor fallo del mercado es el GPS que miente |
| Avisos | Correo opcional a la familia al subir y bajar, por Outbox y Notifications | Llega aunque no tenga smartphone |
| Tiempo real en la página pública | Sondeo cada 15 s, sin SignalR | No abrir el hub a usuarios anónimos |

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST | /api/routes/{id}/passengers/{passengerId}/tracking-link | Admin, Office | Genera (o regenera) el enlace. 200 con `{ url }`. El anterior deja de valer |
| DELETE | /api/routes/{id}/passengers/{passengerId}/tracking-link | Admin, Office | Revoca el enlace. 204 |
| PUT | /api/routes/{id}/passengers/{passengerId}/family-contact | Admin, Office | `{ email?, notifyBoarding }`. 204 |
| GET | /api/public/tracking/{token} | Anónimo | Estado para la familia (ver abajo). Limitado a 30 peticiones/min por IP |

**PassengerTrackingLink** (esquema `routes`, tabla `passenger_tracking_links`): `Id`, `TenantId`, `PassengerId`, `TokenHash`,
`CreatedAt`, `RevokedAt`. Como mucho un enlace activo por pasajero.

**Passenger** gana `FamilyEmail` (opcional, email válido, máx. 200) y `NotifyBoarding` (bool, `false` por defecto).

**Respuesta pública** `GET /api/public/tracking/{token}`:
`{ passengerFirstName, routeName, stopName, tripStatus (NoTrip | InProgress | Finished), passengerStatus (Pending | Boarded | Alighted),
etaMinutes?, bus? { latitude, longitude, at }, lastUpdateAt?, companyName }`.
Nunca incluye apellidos, otros pasajeros, matrícula ni nombre del conductor.

**Evento de integración**: `PassengerBoardingChangedIntegrationEvent(EventId, OccurredAt, TenantId, PassengerId, TripId, Kind, At)`;
Notifications lo consume y, si `NotifyBoarding` y hay `FamilyEmail`, envía el correo.

## Criterios de aceptación

**CA-1. Generar el enlace**
- Dado un pasajero de la empresa A
- Cuando la oficina genera su enlace
- Entonces recibe una URL `/seguimiento/{token}` y en BD solo se guarda el hash del token

**CA-2. Regenerar invalida el anterior**
- Dado un pasajero con enlace
- Cuando la oficina lo regenera o lo revoca
- Entonces el enlace anterior responde 404

**CA-3. Sin viaje en curso**
- Dado un enlace válido y ningún viaje en curso en su ruta
- Cuando la familia lo abre
- Entonces ve el nombre de la ruta y de su parada y "El viaje aún no ha empezado", sin posición

**CA-4. Viaje en curso con el autobús cerca**
- Dado un viaje en curso con la última posición a 1,5 km de la parada del pasajero y de hace 30 s
- Cuando la familia abre el enlace
- Entonces ve el autobús en el mapa y una hora estimada en minutos

**CA-5. Autobús lejos: posición oculta**
- Dado el autobús a más de 2 km de la parada del pasajero
- Cuando la familia abre el enlace
- Entonces ve la hora estimada pero no recibe `bus` (la posición no viaja en la respuesta)

**CA-6. Sin señal**
- Dada una última posición de hace más de 2 minutos
- Entonces no hay `etaMinutes` ni `bus` y la página muestra "Sin señal del autobús" con la hora del último dato

**CA-7. Subida y bajada**
- Dado que el conductor registra la subida y luego la bajada del pasajero
- Cuando la familia abre el enlace
- Entonces ve "Ha subido a las HH:MM" y después "Ha bajado a las HH:MM" (hora de Madrid)

**CA-8. Aviso por correo**
- Dado un pasajero con `FamilyEmail` y `NotifyBoarding = true`
- Cuando el conductor registra su subida
- Entonces se publica el evento por Outbox y Notifications envía un correo a la familia; con `NotifyBoarding = false` no se envía nada

**CA-9. Datos mínimos**
- Cuando la familia abre el enlace
- Entonces la respuesta solo lleva el nombre de pila del pasajero y nunca datos de otros pasajeros, matrícula ni conductor

**CA-10. Token inválido y límite**
- Dado un token inexistente o revocado, entonces 404 (igual que uno mal formado)
- Dado más de 30 peticiones en un minuto desde la misma IP, entonces 429

**CA-11. Aislamiento y permisos**
- Un usuario de la empresa B recibe 404 al generar el enlace de un pasajero de A; un Driver recibe 403

**CA-12. Pantalla pública**
- Dado un enlace válido, cuando se abre `/seguimiento/{token}` en el móvil
- Entonces se ve una página sin menú ni login, con el logo de la empresa, se refresca sola cada 15 s y funciona en modo oscuro
- Y en la pantalla de Rutas la oficina tiene un botón "Enlace para la familia" por pasajero que copia la URL

## Decisiones de implementación (04/12/2026, sin esperar a Juanfran; revisables)

| Tema | Decisión |
|---|---|
| Respuesta pública | Añade `boardedAt` y `alightedAt` (UTC) para mostrar "Ha subido a las HH:MM"; la hora de Madrid la pone el frontend |
| Qué viaje se muestra | El viaje en curso de la ruta; si no hay, el último que terminó hoy (hora de Madrid) como `Finished`; si no, `NoTrip` |
| Hora estimada | Solo con el pasajero pendiente y si el autobús no ha pasado aún su parada; se redondea hacia arriba (3,6 min → 4) |
| Página pública y empresas | El token se busca por su hash con SQL y luego se usa un DbContext fijado a esa empresa (como el simulador GPS); el filtro global nunca se desactiva |
| Nombre de la empresa | Nueva interfaz `ITenantDirectory` en `Tenants.Contracts`. No hay logos en el producto: se muestra la inicial del nombre en un cuadro con el color de la marca |
| Evento | `PassengerBoardingChangedIntegrationEvent` lleva además el nombre de pila, el correo y `NotifyBoarding`, así Notifications no tiene que consultar a Routes. Se publica siempre; Notifications decide si envía |
| Contacto | `notifyBoarding = true` sin correo da 400 |
| Límite por IP | Rate limiter de ASP.NET Core con ventana fija: 30/min por IP **y enlace** (CA-10) y 300/min por IP para toda la página pública. Así muchas familias detrás de la misma IP (wifi del colegio, CGNAT) no se bloquean entre ellas y quien prueba tokens sigue frenado |
| IP detrás del proxy | `X-Forwarded-For` con `ForwardLimit = 1` (cuenta la IP que añade el proxy de Render). Se puede desactivar con `ForwardedHeaders__Enabled=false`, y `docker-compose.yml` lo desactiva porque allí no hay proxy delante |
| Sin señal | La respuesta lleva `signalLost` (viaje en curso sin posición o con la última de hace más de 2 min): la página no deduce "Sin señal" de que falte la ETA |
| Sesión abierta de otra empresa | La página pública no usa el JWT de la petición (el frontend no lo envía a `/api/public/` y el servidor fija la empresa del enlace sin mirar el HttpContext) |
| Menú | `/seguimiento/...` nunca muestra el menú, aunque el navegador tenga una sesión abierta |
| Botón de la oficina | "Enlace para la familia" en cada pasajero del editor de rutas: genera un enlace nuevo (el anterior deja de valer) y copia la URL completa |

## Fuera de alcance

Rol `Family` con cuenta propia, varios pasajeros por familia en una sola página, notificaciones push, SMS o WhatsApp,
ETA con tráfico real, cancelar el viaje de un día desde el enlace.
