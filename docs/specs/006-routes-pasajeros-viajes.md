# Spec 006 · Pasajeros por parada, viajes y registro de subida/bajada

- **Estado:** Implementada
- **Módulo:** Routes
- **Rama:** feature/routes-viajes
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/PassengersEndpointsTests.cs` (CA-1 a CA-5) y `TripsEndpointsTests.cs` (CA-6 a CA-12)

## Contexto

Con las rutas definidas (spec 003), la oficina apunta qué pasajeros (alumnos, trabajadores) suben en cada parada.
Cada día el conductor inicia el viaje de su ruta, marca quién sube y quién baja, y lo finaliza. La oficina ve en todo
momento qué viajes están en marcha (base del mapa en tiempo real, spec 007) y quién va a bordo.

Roles: **Admin** y **Office** gestionan pasajeros y ven todos los viajes de la empresa. **Driver** solo ve y opera los viajes
de las rutas que tiene asignadas (`Route.DriverId` = su claim `sub`).

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/routes/{id}/passengers | Admin, Office | Pasajeros de la ruta, por orden de parada y nombre |
| POST | /api/routes/{id}/passengers | Admin, Office | Alta de un pasajero en una parada. 201 |
| PUT | /api/routes/{id}/passengers/{passengerId} | Admin, Office | Cambia nombre o parada |
| DELETE | /api/routes/{id}/passengers/{passengerId} | Admin, Office | Baja lógica. 204 |
| GET | /api/routes/mine | Driver | Rutas asignadas al conductor, con sus paradas |
| POST | /api/routes/{id}/trips | Admin, Office, Driver asignado | Inicia un viaje de la ruta. 201 |
| GET | /api/routes/trips/active | Admin, Office | Viajes en curso de la empresa |
| GET | /api/routes/trips/{tripId} | Admin, Office, Driver del viaje | Detalle con el estado de cada pasajero |
| POST | /api/routes/trips/{tripId}/boardings | Admin, Office, Driver del viaje | Registra una subida (`Boarded`) o bajada (`Alighted`) |
| POST | /api/routes/trips/{tripId}/finish | Admin, Office, Driver del viaje | Finaliza el viaje |

**Passenger** (tabla `passengers`): `Id`, `TenantId`, `RouteId`, `StopId` (parada de la misma ruta), `FullName` (obligatorio, máx. 100), `DeletedAt`.

**Trip** (tabla `trips`): `Id`, `TenantId`, `RouteId`, `VehicleId` y `DriverId` (copia de la asignación al iniciar), `Status` (`InProgress` | `Finished`),
`StartedAt`, `FinishedAt`. Como mucho un viaje `InProgress` por ruta.

**TripEvent** (tabla `trip_events`): `TripId`, `PassengerId`, `Kind` (`Boarded` | `Alighted`), `At`. El estado de cada pasajero en el viaje
(`Pending` → `Boarded` → `Alighted`) se deduce de sus eventos; solo se permite ese orden.

Errores: 400 con `ValidationProblemDetails` (`FullName`, `StopId`, `Kind`); 404 si la ruta, el pasajero o el viaje no existe, es de otra empresa
o (para Driver) no es suyo; 409 si se rompe una regla de estado.

## Criterios de aceptación

**CA-1. Alta de pasajero en una parada**
- Dada una ruta de la empresa A
- Cuando la oficina da de alta a "Lucía Pérez" en su segunda parada
- Entonces recibe 201 con el pasajero, su parada y el orden de la parada

**CA-2. Validación del pasajero**
- Cuando se da de alta un pasajero sin nombre o en una parada que no es de esa ruta
- Entonces recibe 400 con un error en `FullName` o `StopId` y no se crea nada

**CA-3. Listado, edición y baja de pasajeros**
- Dados tres pasajeros en distintas paradas
- Cuando la oficina pide el listado, entonces salen ordenados por orden de parada y nombre
- Y al editar uno (cambio de parada) o darlo de baja, el listado lo refleja
- Y no se puede dar de baja a un pasajero que va a bordo de un viaje en curso (409)

**CA-4. No se puede quitar una parada con pasajeros**
- Dada una parada con pasajeros activos
- Cuando la oficina edita la ruta sin esa parada
- Entonces recibe 409 y la ruta no cambia
- Y aunque se quite la parada y se dé de alta un pasajero en ella a la vez, nunca queda un pasajero en una parada que ya no existe

**CA-5. Aislamiento y permisos de pasajeros**
- Un usuario de la empresa B recibe 404 en los pasajeros de una ruta de A
- Un Driver recibe 403 en los endpoints de pasajeros; sin autenticar, 401

**CA-6. El conductor ve sus rutas**
- Dadas dos rutas de A, una asignada al conductor C
- Cuando C pide `/api/routes/mine`
- Entonces recibe solo la suya, con sus paradas

**CA-7. Iniciar un viaje**
- Dada una ruta de A con vehículo, conductor C y dos pasajeros
- Cuando C inicia el viaje
- Entonces recibe 201 con el viaje `InProgress`, el vehículo y conductor de la ruta y los dos pasajeros `Pending`
- Y si intenta iniciar otro viaje de la misma ruta recibe 409
- Y un conductor que no es el asignado recibe 404
- Y si la oficina reasigna la ruta a otro conductor con el viaje en curso, el nuevo conductor puede operar ese viaje y el anterior ya no (404)

**CA-8. Registrar subidas y bajadas**
- Dado un viaje en curso
- Cuando el conductor registra la subida de un pasajero y después su bajada
- Entonces el detalle muestra al pasajero `Boarded` y luego `Alighted`
- Y subir dos veces, bajar sin haber subido o volver a subir tras bajar devuelve 409
- Y un pasajero que no es de la ruta devuelve 404
- Y si llegan a la vez varias subidas del mismo pasajero, solo se registra una (las demás, 409)

**CA-9. Finalizar un viaje**
- Dado un viaje en curso
- Cuando el conductor lo finaliza
- Entonces recibe 200 con `Finished` y `FinishedAt`, ya no admite subidas ni bajadas (409) y se puede iniciar otro viaje de la ruta
- Y no se puede dar de baja una ruta con un viaje en curso (409)
- Y el detalle de un viaje muestra los pasajeros que tenía la ruta al iniciarlo, aunque después se den de baja o se añadan otros

**CA-10. Viajes en curso de la empresa**
- Dados un viaje en curso y otro finalizado en A, y uno en curso en B
- Cuando la oficina de A pide `/api/routes/trips/active`
- Entonces recibe solo el de A en curso, con el nombre de la ruta y cuántos pasajeros van a bordo

**CA-11. Aislamiento de viajes**
- Un usuario de B recibe 404 al ver, registrar o finalizar un viaje de A, o al iniciar un viaje de una ruta de A

**CA-12. Permisos de viajes**
- Sin autenticar, 401 en todos los endpoints de viajes
- Un Driver recibe 403 en `/api/routes/trips/active`; Admin y Office pueden operar cualquier viaje de su empresa

## Fuera de alcance

- Posición GPS y mapa (spec 007). Incidencias (spec 005).
- Avisos a familias al subir/bajar (Fase 3, Notifications).
- Pasajeros con varias paradas (ida y vuelta distintas) y calendario de ausencias.
