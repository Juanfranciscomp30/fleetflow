# Spec 028 · Decisiones de Juanfran sobre las suposiciones de las specs 004 y 021-026

- **Estado:** Implementada
- **Módulo:** Fleet, Routes, Frontend
- **Rama:** feature/decisiones-specs-028
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/ExpiredDocumentsBlockTests.cs` (CA-1 a CA-4),
  `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/TrackingLinkExpiryTests.cs` (CA-6 y CA-7), `FamilyNoticeTests.CA8_spec028_*` (CA-8), `tests/FleetFlow.IntegrationTests/DemoSeed/DemoSeedTests.cs` (CA14_spec028, datos de demo),
  `frontend/src/app/routes/routes-list/route-editor-page.decisions.spec.ts` (CA-5 y CA-10),
  `frontend/src/app/routes/driver/driver-page.decisions.spec.ts` y `live-map-page.spec.ts` (CA5_spec028) (CA-5),
  `frontend/src/app/routes/family-tracking/family-tracking-page.decisions.spec.ts` (CA-9)

## Contexto

Las specs 004 y 021-026 se escribieron con suposiciones "revisables" porque Juanfran estaba de viaje. El 09/12/2026
las repasó una a una. Esta spec deja constancia de sus decisiones **sin editar las specs pasadas**: donde una suposición de
una spec anterior choca con esta tabla, manda esta spec.

## Decisiones de Juanfran (09/12/2026)

| Spec | Suposición original | Decisión | Cambia código |
|---|---|---|---|
| 022 Caducidades | Un documento caducado solo avisa; no impide salir | **Bloquear**: un autocar con un documento caducado no puede trabajar ("si el documento está caducado no podemos trabajar con ese vehículo") | Sí (CA-1 a CA-5) |
| 023 Revisión de salida | Obligatoria, 8 puntos fijos; si algo falla, sale igual y se crea incidencia | Se queda así | No |
| 021 Seguimiento de familias | El enlace no caduca | **Caduca al final del curso** y el curso siguiente se genera uno diferente; durante el curso las familias pueden tenerlo fijado | Sí (CA-6 a CA-9) |
| 024 Presupuestos | Precio a mano, IVA 10 %, validez 30 días, "aceptado" lo marca la oficina | Se queda así | No |
| 025 Avisos de retraso | Solo manuales desde la oficina, como mucho uno cada 15 min | Se queda así | No |
| 026 Sillas de ruedas | Si el autocar no tiene plazas adaptadas suficientes, no deja asignarlo | Se mantiene el bloqueo, pero **debe avisar claramente** de que ese autocar no se puede asignar por falta de plaza adaptada | Sí, solo pantalla (CA-10) |
| 004 Facturación | IVA 10 % fijo y no se factura el mes en curso | Se queda así | No |

## Suposiciones (decididas sin esperar; revisables)

| Tema | Decisión | Motivo |
|---|---|---|
| Qué documentos bloquean | Los del **vehículo**: ITV, seguro y tacógrafo. Los del conductor (carnet, CAP, tarjeta de tacógrafo, reconocimiento médico) siguen solo avisando | Juanfran habló del vehículo; bloquear al conductor es otra regla que puede decidir aparte |
| Desde cuándo bloquea | Desde el día siguiente a la fecha de caducidad (estado `Expired` de la spec 022). Un documento que caduca hoy todavía vale | Coherente con el semáforo: vale hasta el final del día |
| Dónde bloquea | Al **iniciar un viaje** (conductor u oficina) y al **asignar** ese autocar a una ruta. Un viaje que ya está en curso no se corta | No dejar un autobús con niños a mitad de ruta |
| Reasignar el mismo autocar | No se bloquea (p. ej. para cambiar solo el conductor), igual que en la spec 026 | No impedir tocar una ruta cuyo autocar caducó después |
| Fin de curso | El 30 de junio (incluido, hora de Madrid). Un enlace generado entre el 1 de julio y el 31 de diciembre vale hasta el 30 de junio del año siguiente; uno generado entre enero y junio, hasta el 30 de junio de ese año | Los cursos escolares en España acaban en junio; julio y agosto ya cuentan para el curso siguiente |
| Enlace caducado | La página pública responde **410** y la familia ve "Este enlace era del curso pasado y ya no funciona. Pide a la empresa el enlace del curso nuevo". Un token inexistente o revocado sigue dando 404 | La familia sabe qué hacer en vez de ver un error genérico |
| Curso siguiente | La oficina genera el nuevo con el mismo botón "Enlace para la familia": siempre sale un token diferente. El pasajero con el enlace caducado aparece sin enlace (`hasTrackingLink = false`) | Sin trabajos automáticos que manden enlaces sin que la oficina lo sepa |
| Enlaces que ya existen | Caducan al final del curso en el que se crearon (todos los actuales, el 30/06/2027) | La migración calcula la fecha desde `CreatedAt` |
| Aviso de retraso (025) | El correo no lleva el enlace si está caducado | No mandar un enlace que no funciona |
| Datos de demo (011) | El cargador crea los documentos antes de asignar rutas e iniciar el viaje, la ITV de 1234KLM pasa a 45 días y, al relanzarlo, renueva los documentos de los autocares de las rutas que caduquen en menos de 14 días. 3456NPR sigue con el seguro caducado para enseñar el bloqueo | Que la demo no se bloquee sola entre el 15 y el 22/12 |

## Modelo y endpoints

| Método | Ruta | Rol | Cambio |
|---|---|---|---|
| POST | /api/routes/{id}/trips | Admin, Office, Driver | 409 "Documentación caducada" si el autocar de la ruta tiene un documento caducado |
| PUT | /api/routes/{id}/assignment | Admin, Office | 409 "Documentación caducada" al cambiar a un autocar con un documento caducado |
| POST | /api/routes/{id}/passengers/{passengerId}/tracking-link | Admin, Office | La respuesta gana `expiresOn` (fecha de fin de curso) |
| GET | /api/public/tracking/{token} | Anónimo | 410 si el enlace caducó |

- **PassengerTrackingLink** gana `ExpiresAt` (instante UTC del 1 de julio a las 00:00 de Madrid).
- **Fleet.Contracts**: `IVehicleDirectory.GetExpiredDocumentsAsync(vehicleId)` devuelve la matrícula y los documentos
  caducados del autocar (tipo y fecha). Routes solo usa el contrato (regla 1 de arquitectura).
- Mensaje del 409: "El autocar 1234KLM no puede salir: tiene la documentación caducada (ITV del 03/12/2026). Renueva el documento en Flota."
  (al asignar: "El autocar 1234KLM no se puede asignar: ..."). Varios documentos van separados por comas.

## Criterios de aceptación

**CA-1. No sale un autocar con un documento caducado (022)**
- Dada una ruta cuyo autocar tiene la ITV caducada ayer
- Cuando el conductor (con la revisión de salida) o la oficina inicia el viaje
- Entonces recibe 409 con título "Documentación caducada" y un detalle que nombra la matrícula, el documento y su fecha, y no se crea ningún viaje

**CA-2. Lo que no bloquea**
- Dado un documento del autocar que caduca hoy, o un documento caducado del conductor, entonces el viaje se inicia
- Dado el documento caducado, cuando la oficina lo renueva (nueva fecha), entonces el viaje se inicia

**CA-3. No se asigna un autocar con un documento caducado**
- Dada una ruta sin autocar
- Cuando la oficina le asigna un autocar con el seguro caducado
- Entonces recibe 409 "Documentación caducada" y la ruta no cambia
- Y si el autocar ya estaba asignado, reasignarlo para cambiar solo el conductor sí se guarda

**CA-4. Aislamiento**
- Los documentos de otra empresa no cuentan; un usuario de la empresa B sigue recibiendo 404 en las rutas de A

**CA-5. Pantallas (022)**
- En el editor de la ruta, el autocar con documentos caducados sale en el selector como "· documentación caducada" y, si se elige,
  aparece el aviso "No se puede asignar 5678LMN: tiene la documentación caducada (ITV del 03/12/2026). Renuévala en Flota."
  y el botón "Asignar" queda desactivado
- En "Mi ruta" del conductor, el 409 se muestra con su detalle y no desaparece al refrescar el viaje
- En el mapa de la oficina, el 409 al iniciar un viaje muestra el detalle de la API

**CA-6. El enlace caduca al final del curso (021)**
- Cuando la oficina genera un enlace el 09/12/2026, entonces `expiresOn` es el 30/06/2027
- Y un enlace generado el 01/07/2027 vale hasta el 30/06/2028; uno generado el 30/06/2027, hasta ese mismo día

**CA-7. Enlace caducado**
- Dado un enlace cuya fecha de fin de curso ya pasó
- Cuando la familia lo abre, entonces recibe 410 y el pasajero sale sin enlace (`hasTrackingLink = false`)
- Y cuando la oficina genera uno nuevo, el token es distinto y funciona

**CA-8. El aviso de retraso no lleva enlaces caducados (025)**
- Dado un pasajero con correo de la familia y su enlace caducado
- Cuando la oficina envía un aviso de retraso, entonces el correo le llega sin enlace de seguimiento

**CA-9. Pantallas (021)**
- La página pública con un enlace caducado muestra "Este enlace era del curso pasado y ya no funciona" y deja de refrescarse
- Al copiar el enlace, la oficina ve hasta qué día vale ("válido hasta el 30/06/2027")

**CA-10. Aviso claro de plaza adaptada (026)**
- Dada una ruta con 2 pasajeros que necesitan silla de ruedas
- Entonces en el selector los autocares con menos plazas adaptadas salen como "· sin plaza adaptada"; si la oficina elige uno,
  ve el aviso "No se puede asignar 5678LMN: tiene 0 plazas adaptadas y la ruta necesita 2" y el botón "Asignar" queda desactivado
- Y si aun así la API responde 409 (otro cambió los datos), el motivo se muestra junto al botón "Asignar", no solo arriba de la página

## Fuera de alcance

Bloquear por documentos del conductor, cortar un viaje en curso cuando caduca un documento, generar y enviar los enlaces del
curso nuevo automáticamente, cambiar las reglas de 023, 024, 025 y 004 (confirmadas tal cual).
