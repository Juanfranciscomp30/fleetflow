# Spec 005 · Incidencias con estados

- **Estado:** Implementada
- **Módulo:** Incidents (módulo nuevo)
- **Rama:** feature/incidents
- **Tests:** `tests/Modules/FleetFlow.Modules.Incidents.UnitTests` (CA-5, máquina de estados), `tests/Modules/FleetFlow.Modules.Incidents.IntegrationTests` (CA-1 a CA-4 y CA-6 a CA-12) y `frontend/src/app/incidents/*.spec.ts` (CA-13)

## Contexto

En el día a día de una empresa de transporte pasan cosas: un autobús se avería, una ruta llega tarde, hay un golpe en un aparcamiento o un pasajero da un problema.
Hoy eso se avisa por WhatsApp y se pierde. Con esta spec, **el conductor o la oficina reportan la incidencia** asociada a un vehículo y/o a una ruta,
y **la oficina la gestiona** por estados hasta cerrarla, dejando un historial de quién hizo qué y cuándo.

Roles (claim `role`): **Admin** y **Office** ven todas las incidencias de su empresa y cambian su estado. **Driver** puede reportar y ver solo las que ha reportado él.

## Decisiones

- **Módulo propio `Incidents`** (esquema `incidents`), en lugar de meterlo en Routes: así no depende de la rama de Routes y una incidencia puede ser de un vehículo sin ruta.
  Si más adelante se quiere dentro de Routes, se mueve el módulo entero (no lo referencia nadie salvo el host).
- **Vehículo validado contra Fleet** mediante una interfaz de `Fleet.Contracts` (`IVehicleDirectory`): no se puede asociar un vehículo inexistente, dado de baja o de otra empresa.
  La misma interfaz da la lista de vehículos activos para el desplegable. Es la única excepción a "no tocar archivos de otro módulo": el contrato lo define y lo implementa Fleet.
- **Ruta sin validar por ahora**: se guarda el `RouteId`, pero Routes aún no publica un contrato para comprobarla. Se validará cuando lo haga (misma idea que con Fleet).
- **Eventos por Outbox**: al reportar y al cambiar de estado se guarda un evento de integración en `incidents.outbox_messages` en la **misma transacción**.
  Un proceso en segundo plano los entrega a los `IIntegrationEventHandler<T>` registrados (SharedKernel) y los marca como procesados.
  Hoy no hay consumidores: el módulo Notifications se suscribirá más adelante. El Outbox vive en el módulo; se subirá al SharedKernel cuando un segundo módulo publique eventos.

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/incidents?status=Open | Admin, Office, Driver | Listado, de la más reciente a la más antigua. Filtro opcional por estado. Driver: solo las suyas |
| GET | /api/incidents/vehicles | Admin, Office, Driver | Vehículos activos de la empresa para el desplegable del reporte (el conductor no tiene acceso a /api/fleet) |
| GET | /api/incidents/{id} | Admin, Office, Driver | Detalle con el historial de estados. Driver: solo las suyas |
| POST | /api/incidents | Admin, Office, Driver | Reportar. 201 + `Location` |
| POST | /api/incidents/{id}/status | Admin, Office | Cambiar de estado (`{ "status": "InProgress", "comment": "..." }`). 200 con el detalle |

**Incident** (esquema `incidents`, tabla `incidents`):

| Campo | Tipo | Reglas |
|---|---|---|
| `Id` | Guid | Lo genera el servidor |
| `TenantId` | Guid | Del claim `tenant_id`; nunca del cuerpo |
| `Type` | enum | `Breakdown` (avería), `Delay` (retraso), `Accident` (accidente), `Passenger` (pasajero). Obligatorio |
| `Title` | string | Obligatorio, máx. 120 |
| `Description` | string? | Opcional, máx. 2000 |
| `VehicleId` | Guid? | Vehículo activo de la empresa (se comprueba en Fleet) |
| `RouteId` | Guid? | Ruta de la empresa (sin validar hasta que Routes publique su contrato) |
| `Status` | enum | `Open` al reportar |
| `ReportedBy` | string | Claim `sub` del usuario |
| `ReportedAt` | DateTimeOffset | Lo pone el servidor |
| `History` | lista | Un registro por cambio de estado: `From`, `To`, `Comment`, `ChangedBy`, `ChangedAt` |

Hace falta **al menos uno** de `VehicleId` o `RouteId`.

**Transiciones válidas** (cualquier otra devuelve 409):

```
Open ──────► InProgress ──────► Resolved ──────► Closed
  │                ▲                │
  │                └────────────────┘  (reabrir: no estaba arreglado)
  └──────────────────────────────────────────────► Closed  (descartada: duplicada, falsa alarma)
```

- Pasar a `Resolved` exige un `comment` (qué se hizo). `Closed` es final.
- `AllowedTransitions` del detalle va vacío para el conductor (no puede cambiar estados).
- Concurrencia optimista (`xmin` de PostgreSQL): si dos personas cambian el estado a la vez, gana la primera y la segunda recibe 409.
- Un `Guid` vacío no cuenta como vehículo ni como ruta.
- Errores: 400 con `ValidationProblemDetails` (un error por campo), 404 si no existe o es de otra empresa (o, para Driver, si no es suya), 409 si la transición no es válida.

**Eventos de integración** (`FleetFlow.Modules.Incidents.Contracts`):
- `IncidentReportedIntegrationEvent(EventId, OccurredAt, TenantId, IncidentId, Type, Title, VehicleId, RouteId)`
- `IncidentStatusChangedIntegrationEvent(EventId, OccurredAt, TenantId, IncidentId, From, To)`

## Criterios de aceptación

**CA-1. Reportar una incidencia**
- Dado un conductor de la empresa A y un vehículo activo de A
- Cuando reporta una avería con título, descripción y ese vehículo
- Entonces recibe 201 con la incidencia en estado `Open`, `ReportedBy` = su `sub`, y una cabecera `Location` a su detalle

**CA-2. Validación de datos**
- Dado un usuario de oficina de la empresa A
- Cuando reporta una incidencia sin tipo válido, sin título (o con más de 120 caracteres), con descripción de más de 2000, o sin vehículo ni ruta
- Entonces recibe 400 con un error por cada campo inválido y no se crea nada

**CA-3. El vehículo tiene que ser de la empresa**
- Dado un vehículo de la empresa B, o un vehículo de A dado de baja, o un Id inexistente
- Cuando un usuario de A reporta una incidencia con ese `VehicleId`
- Entonces recibe 400 con error en `VehicleId`

**CA-4. Una incidencia solo con ruta**
- Dado un usuario de oficina de A
- Cuando reporta un retraso indicando solo `RouteId`
- Entonces recibe 201

**CA-5. Máquina de estados**
- Dada una incidencia en cada estado
- Cuando se intenta cada transición
- Entonces solo se permiten Open→InProgress, Open→Closed, InProgress→Resolved, Resolved→Closed y Resolved→InProgress; pasar a Resolved sin comentario no se permite
- (Test unitario del dominio.)

**CA-6. Flujo completo con historial**
- Dada una incidencia `Open` de A
- Cuando la oficina la pasa a `InProgress` y luego a `Resolved` con comentario
- Entonces cada paso devuelve 200 con el nuevo estado y el detalle muestra el historial en orden (Open→InProgress, InProgress→Resolved con su comentario, quién y cuándo)

**CA-7. Transición inválida**
- Dada una incidencia `Open`
- Cuando la oficina intenta pasarla a `Resolved`, o una `Closed` a cualquier estado
- Entonces recibe 409 y el estado no cambia

**CA-8. Listado y filtro**
- Dado que A tiene incidencias en varios estados
- Cuando la oficina pide el listado, con y sin `?status=Open`
- Entonces recibe las de A de la más reciente a la más antigua, y con el filtro solo las abiertas

**CA-9. El conductor solo ve las suyas y no gestiona**
- Dado que en A el conductor 1 y el conductor 2 han reportado una incidencia cada uno
- Cuando el conductor 1 pide el listado o el detalle de la del conductor 2
- Entonces el listado solo trae la suya y el detalle ajeno da 404
- Y si intenta cambiar el estado de cualquier incidencia recibe 403

**CA-10. Aislamiento multiempresa**
- Dada una incidencia de A
- Cuando un usuario de B pide su detalle o cambia su estado
- Entonces recibe 404, la incidencia sigue igual y el listado de B no la incluye
- Y un `tenantId` enviado en el cuerpo se ignora

**CA-11. Seguridad**
- Dado un usuario sin autenticar, o autenticado sin claim `tenant_id`
- Cuando llama a cualquier endpoint de incidencias
- Entonces recibe 401 o 403 respectivamente

**CA-12. Eventos por Outbox**
- Dado un consumidor registrado de los eventos de incidencias
- Cuando se reporta una incidencia y luego cambia de estado
- Entonces el consumidor recibe `IncidentReportedIntegrationEvent` y `IncidentStatusChangedIntegrationEvent` con los datos de la incidencia y su empresa, y los mensajes quedan marcados como procesados

**CA-13. Pantalla en Angular**
- Dado un usuario de oficina en el frontend
- Cuando abre la pantalla de Incidencias
- Entonces ve una tabla (tipo, título, estado, fecha) filtrable por estado, puede reportar una nueva y, en el detalle, ve el historial y solo los botones de las transiciones válidas
- (Tests unitarios del componente y del servicio en Angular.)

## Fuera de alcance

- Envío real de avisos (correo, push, SignalR): lo hará Notifications consumiendo estos eventos.
- Adjuntar fotos, prioridad/gravedad y asignar la incidencia a una persona.
- Validar `RouteId` contra Routes (ver Decisiones).
- Editar o borrar una incidencia: se corrige con un comentario en el siguiente cambio de estado.
- Paginación del listado.
