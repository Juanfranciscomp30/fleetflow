# Spec 023 · Revisión de salida del conductor

- **Estado:** Aprobada (04/12/2026)
- **Módulo:** Routes, Incidents, Frontend
- **Rama:** feature/routes-revision-salida
- **Tests:** `TripInspectionTests` (Routes, integración: CA-1 a CA-7) y `driver-page.inspection.spec.ts` (Angular: CA-8)

## Contexto

Antes de arrancar, el conductor debería comprobar luces, neumáticos, frenos o el extintor. Hoy se hace de memoria o en
papel. Las herramientas de flota del mercado (Fleetio, inspecciones DVIR en EE. UU.) lo resuelven con una lista en el móvil
del conductor; si algo falla, el taller se entera al momento (ver el estudio de mercado del 04/12/2026).

En FleetFlow encaja con lo que ya hay: la pantalla Mi ruta (spec 015) pide la revisión al iniciar el viaje, y un punto
marcado como fallo abre una incidencia de tipo avería (spec 005) sin que nadie la tenga que escribir.

## Suposiciones (decididas sin esperar; revisables)

| Tema | Decisión | Motivo |
|---|---|---|
| Lista | Fija para el MVP, 8 puntos: luces, neumáticos, frenos, retrovisores, limpieza, extintor, botiquín, cinturones | Personalizarla por empresa es otra spec |
| Obligatoria | Sí: no se puede iniciar el viaje sin enviar la revisión | Si es opcional, nadie la hace |
| Fallo | Se puede salir igual (lo decide el conductor), pero se crea una incidencia `Breakdown` por Outbox | Un retrovisor rayado no debe parar una ruta escolar |
| Dónde vive | Routes (`TripInspection` asociada al viaje) | Va unida a iniciar el viaje |

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST | /api/routes/{id}/trips | Driver asignado, Admin, Office | (spec 006) ahora exige `inspection` en el cuerpo si lo inicia un Driver |
| GET | /api/routes/inspection-items | Driver, Admin, Office | Los 8 puntos con su clave y texto en español |
| GET | /api/routes/trips/{tripId}/inspection | Admin, Office, Driver del viaje | La revisión del viaje |

`inspection`: `{ items: [{ key, ok, note? }] }`. Debe traer los 8 puntos una sola vez; `note` obligatoria (máx. 200) si `ok = false`.

**TripInspection** (esquema `routes`, tabla `trip_inspections`): `TripId`, `TenantId`, `DriverId`, `VehicleId`, `Items` (jsonb), `SubmittedAt`.

**Evento**: `TripInspectionFailedIntegrationEvent(EventId, OccurredAt, TenantId, TripId, VehicleId, RouteId, FailedItems)`;
Incidents lo consume y crea una incidencia `Breakdown` con título "Revisión de salida: {puntos}" y las notas en la descripción.

## Criterios de aceptación

**CA-1. Revisión correcta**
- Dado un conductor asignado a una ruta
- Cuando inicia el viaje con los 8 puntos en `ok`
- Entonces el viaje empieza (201) y la revisión queda guardada; no se crea ninguna incidencia

**CA-2. Sin revisión no hay viaje**
- Cuando un Driver inicia el viaje sin `inspection`, con puntos repetidos o con menos de 8
- Entonces recibe 400 y el viaje no empieza

**CA-3. Fallo sin nota**
- Cuando un punto va con `ok = false` y sin `note`, entonces 400 con error en ese punto

**CA-4. Fallo crea incidencia**
- Dado que el conductor marca "neumáticos" como fallo con la nota "rueda trasera baja"
- Cuando inicia el viaje
- Entonces el viaje empieza y, por Outbox, aparece una incidencia `Open` de tipo `Breakdown` con el vehículo y la ruta del viaje y esa nota

**CA-5. Oficina inicia sin revisión**
- Cuando un Admin u Office inicia el viaje (caso excepcional), entonces no se exige revisión y el detalle lo indica como "Sin revisión"

**CA-6. Consulta**
- Dada una revisión enviada, cuando la oficina pide `/inspection` del viaje, entonces ve los 8 puntos, quién la hizo y a qué hora

**CA-7. Aislamiento y permisos**
- Un usuario de la empresa B recibe 404 en la revisión de un viaje de A; otro conductor de A, también 404

**CA-8. Pantalla en el móvil**
- Dado un conductor en Mi ruta, cuando pulsa "Iniciar viaje"
- Entonces ve los 8 puntos como interruptores grandes (todos en OK por defecto), al marcar uno como fallo aparece el campo de nota, y "Confirmar y salir" inicia el viaje
- Y si hubo fallos, un aviso le confirma "Se ha avisado al taller"

## Fuera de alcance

Lista personalizable por empresa, fotos del fallo, firma del conductor, revisión al terminar el viaje, bloquear el vehículo.

## Decisiones de implementación

- **Cuerpo de `POST /api/routes/{id}/trips`**: `{ "inspection": { "items": [{ "key", "ok", "note" }] } }`, opcional. El endpoint lo
  lee a mano porque con `[FromBody]` opcional una petición sin `Content-Type` (la oficina inicia sin cuerpo) no encontraba el endpoint.
- **Orden de comprobaciones**: primero la ruta (otra empresa u otro conductor → 404), después la revisión (400) y por último
  "ya hay un viaje en curso" (409). Así no se filtra información con un 400.
- **Errores**: `Inspection` si falta; `Inspection.Items[i].Key` si un punto es desconocido o está repetido; `Inspection.Items`
  si faltan puntos; `Inspection.Items[i].Note` si un fallo no trae nota o supera 200 caracteres (CA-3: error en ese punto).
- **Claves de los 8 puntos**: `lights`, `tires`, `brakes`, `mirrors`, `cleanliness`, `fireExtinguisher`, `firstAidKit`, `seatBelts`
  (`InspectionItems` en `Routes.Contracts`). Se guardan siempre en ese orden.
- **Oficina**: Admin/Office pueden iniciar sin revisión; si la envían, se valida y se guarda igual (con su usuario como `DriverId`).
- **"Sin revisión" (CA-5)**: `TripDto.InspectionStatus` vale `None`, `Ok` o `WithFailures`. `GET .../inspection` de un viaje sin
  revisión devuelve 404.
- **Permisos de `GET .../inspection`**: los mismos que el detalle del viaje (Admin/Office de la empresa y el conductor que tiene la
  ruta asignada ahora); al resto, 404.
- **Persistencia**: `routes.trip_inspections` con clave `TripId` (una revisión por viaje, borrado en cascada con el viaje) y los
  puntos en la columna jsonb `Items`; query filter por `TenantId`.
- **Outbox de Routes**: se reutiliza el que añadió la spec 021 (`AddOutbox()` + `OutboxProcessor<RoutesDbContext>`). El evento se
  guarda en la misma transacción que el viaje. Migración `TripInspections`, después de `FamilyTracking`.
- **Evento**: `TripInspectionFailedIntegrationEvent` lleva además `DriverId` (quién hizo la revisión), para que la incidencia salga
  como reportada por el conductor y él también la vea en su lista. `FailedItems` lleva clave, texto y nota.
- **Incidencia (Incidents)**: título "Revisión de salida: Neumáticos, Frenos…" (recortado a 120) y en la descripción una línea por
  fallo "Neumáticos: rueda trasera baja". El consumidor es idempotente: la incidencia toma el `EventId` como Id, así que una
  segunda entrega choca con la clave primaria y se ignora (sin `IgnoreQueryFilters`). También publica `IncidentReportedIntegrationEvent` como un reporte manual.
- **Pantalla Mi ruta**: los 8 puntos están copiados en el frontend (`INSPECTION_ITEMS`) para no depender de otra petición antes de
  salir; deben coincidir con `GET /api/routes/inspection-items`. "Confirmar y salir" se desactiva mientras un fallo no tenga nota.

Estado: Implementada (PR #31)
