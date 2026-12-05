# Spec 025 · Aviso de retraso a las familias de la ruta

- **Estado:** Implementada (PR #33)
- **Módulo:** Routes, Incidents, Notifications, Frontend
- **Rama:** feature/routes-avisos-retraso
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/FamilyNoticeTests.cs` (CA-1 a CA-7), `frontend/src/app/routes/family-tracking/family-tracking-page.notice.spec.ts` (CA-5) y `frontend/src/app/incidents/incidents-page.family-notice.spec.ts` (CA-8)
- **Depende de:** spec 021 (enlace y correo de la familia)

## Contexto

En las quejas del transporte escolar en España se repite lo mismo: el autobús llega 40 o 50 minutos tarde y "no hay
información" para las familias ni para el colegio (Valencia Plaza, 2023; ver el estudio de mercado del 04/12/2026).
FleetFlow ya sabe cuándo hay un retraso o una avería (incidencias, spec 005) y en qué ruta. Esta spec cierra el círculo:
cuando la oficina confirma una incidencia de retraso o avería en una ruta, las familias de esa ruta se enteran solas,
por correo y en su enlace de seguimiento, sin una sola llamada.

Roles: Admin y Office deciden si se avisa. El conductor solo reporta, como hoy.

## Suposiciones (decididas sin esperar; revisables)

| Tema | Decisión | Motivo |
|---|---|---|
| Quién dispara el aviso | La oficina, con un botón "Avisar a las familias" en la incidencia, y un mensaje editable | Un aviso automático por cada reporte del conductor podría alarmar por nada |
| Tipos | Solo incidencias `Delay` o `Breakdown` con `RouteId` | Son las que cambian la hora de llegada |
| Retraso estimado | Campo opcional `delayMinutes` (5-180) | Da una cifra concreta a la familia |
| A quién | Pasajeros activos de la ruta con `FamilyEmail` (spec 021), aunque no tengan `NotifyBoarding` | Un retraso importa a todas las familias |
| Repetir | Como mucho un aviso por incidencia cada 15 min | Evitar ráfagas de correos |
| Enlace de seguimiento | Muestra un banner con el último aviso mientras la incidencia siga `Open` o `InProgress` | La familia que no mira el correo también se entera |

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST | /api/incidents/{id}/family-notice | Admin, Office | `{ message, delayMinutes? }`. 202 con `{ recipients }` |
| GET | /api/public/tracking/{token} | Anónimo | (spec 021) gana `notice? { message, delayMinutes, at }` |

**IncidentFamilyNotice** (esquema `incidents`): `Id`, `TenantId`, `IncidentId`, `Message` (obligatorio, 10-500), `DelayMinutes?`, `SentBy`, `SentAt`.

**Evento**: `FamilyNoticeRequestedIntegrationEvent(EventId, OccurredAt, TenantId, IncidentId, RouteId, Message, DelayMinutes)`.
Routes lo consume para el banner del enlace; Notifications obtiene los correos de la ruta por el contrato de Routes y envía un correo a cada uno.

## Criterios de aceptación

**CA-1. Avisar de un retraso**
- Dada una incidencia `Delay` abierta en la ruta R con 3 pasajeros, 2 de ellos con correo de familia
- Cuando la oficina avisa con "Retraso por tráfico en la V-21" y 20 minutos
- Entonces recibe 202 con `recipients = 2` y, por Outbox, se envían 2 correos

**CA-2. Tipo o ruta no válidos**
- Dada una incidencia de tipo `Passenger`, o sin ruta, cuando se intenta avisar, entonces 409 y no se envía nada

**CA-3. Validación**
- Con un mensaje de menos de 10 caracteres o `delayMinutes` fuera de 5-180, entonces 400 con un error por campo

**CA-4. Antirráfaga**
- Dado un aviso enviado hace 5 minutos para la misma incidencia, cuando se intenta otro, entonces 429

**CA-5. Banner en el enlace de la familia**
- Dado un aviso enviado y la incidencia `InProgress`
- Cuando la familia abre su enlace (spec 021)
- Entonces ve el mensaje y "unos 20 minutos de retraso"; cuando la incidencia pasa a `Resolved` o `Closed`, el banner desaparece

**CA-6. Datos mínimos en el correo**
- Entonces el correo lleva el nombre de la empresa, la ruta, el mensaje, el retraso y el enlace de seguimiento del pasajero, y ningún otro dato de la incidencia

**CA-7. Aislamiento y permisos**
- Un usuario de la empresa B recibe 404 al avisar sobre una incidencia de A; un Driver recibe 403

**CA-8. Pantalla**
- Dada una incidencia de retraso o avería con ruta, entonces su detalle tiene el botón "Avisar a las familias", con el mensaje y los minutos, y tras enviarlo un aviso dice "Avisadas N familias"

## Decisiones de implementación (04/12/2026, sin esperar a Juanfran; revisables)

| Tema | Decisión |
|---|---|
| Enlace en el correo | En BD solo está el hash del token (spec 021), así que no se puede leer. Los enlaces nuevos usan como token `HMAC-SHA256(secreto, Id del enlace)` en base64url (43 caracteres, igual que antes): la BD sigue guardando solo el hash y sin el secreto no se puede rehacer, pero el servidor sí puede para el correo. Secreto: `Routes:TrackingLinks:Secret` o, si falta, `Jwt:SigningKey`. Los enlaces generados antes de esta spec siguen valiendo, pero su correo dice "usa el enlace que te dio la empresa" (basta regenerarlo para que vaya en el correo) |
| URL del enlace | `Notifications:PublicBaseUrl`; si falta, `RENDER_EXTERNAL_URL` (la pone Render); si no, `http://localhost:8080` |
| Orden de las respuestas | 404 (no existe o es de otra empresa) → 400 → 409 → 429 |
| Estado de la incidencia | También 409 si está `Resolved` o `Closed`: el banner no se vería y avisar ya no tiene sentido |
| `recipients` | Pasajeros activos de la ruta con correo de familia; un correo por pasajero (dos hermanos con el mismo correo reciben dos, cada uno con su enlace). Con 0 también es 202 y el banner sale igual |
| Antirráfaga | Se bloquea la fila de la incidencia (`FOR UPDATE`) antes de leerla: dos clics a la vez no mandan dos avisos, y un cambio de estado simultáneo ya confirmado se ve (409 si quedó resuelta) |
| Banner en Routes | Routes guarda una copia del aviso (`routes.route_family_notices`, Id = EventId, idempotente) al consumir el evento. Si se muestra lo decide el estado **actual** de la incidencia, que Routes pregunta a Incidents en el momento (`IIncidentStatusDirectory` de `Incidents.Contracts`): así el banner no depende del orden en que lleguen los eventos y, si la incidencia se reabre, vuelve. El enlace muestra el último aviso activo de la ruta, haya viaje o no |
| Entrega | Al menos una vez (Outbox de Incidents). Un fallo con una familia se registra en el log y no hace fallar el mensaje (si no, el reintento repetiría el correo a las demás); solo si fallan todas (SMTP caído) se reintenta entero |
| Pantalla | El formulario (mensaje y minutos) sale en el detalle solo para retrasos o averías con ruta, abiertas o en curso, y para quien puede cambiar estados (el conductor no). Tras enviar, "Avisadas N familias" en el propio detalle |
| Tests | Los de backend están en `Routes.IntegrationTests` porque allí ya están el SMTP falso y la página pública de la spec 021 |

## Fuera de alcance

SMS, WhatsApp o push; avisos automáticos sin la oficina; avisar al colegio; traducción del mensaje.
