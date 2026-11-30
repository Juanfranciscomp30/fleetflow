# Spec 003 · Rutas con paradas ordenadas y asignación de vehículo y conductor

- **Estado:** Implementada
- **Módulo:** Routes
- **Rama:** feature/routes-rutas-paradas
- **Tests:** `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/RoutesEndpointsTests.cs` (CA-1 a CA-10)

## Contexto

La oficina de una empresa de transporte escolar define sus rutas: un nombre ("Colegio San José – mañana") y una lista
ordenada de paradas con su posición en el mapa y su hora prevista. A cada ruta le asigna el vehículo y el conductor
que la hacen. Es la base de los viajes, los pasajeros (spec 004) y el mapa en tiempo real (spec 005).

Roles: **Admin** y **Office** gestionan las rutas. **Driver** no tiene acceso a estos endpoints (verá sus rutas en la spec 004).

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/routes | Admin, Office | Rutas activas de la empresa, ordenadas por nombre, con nº de paradas |
| GET | /api/routes/{id} | Admin, Office | Detalle con las paradas en orden |
| POST | /api/routes | Admin, Office | Alta con sus paradas. 201 + cabecera `Location` |
| PUT | /api/routes/{id} | Admin, Office | Edición completa: nombre y lista de paradas (reemplaza la anterior) |
| DELETE | /api/routes/{id} | Admin, Office | Baja lógica. 204 |
| PUT | /api/routes/{id}/assignment | Admin, Office | Asigna (o quita, con `null`) vehículo y conductor |

**Route** (esquema `routes`, tabla `routes`):

| Campo | Tipo | Reglas |
|---|---|---|
| `Id` | Guid | Lo genera el servidor |
| `TenantId` | Guid | Sale del claim `tenant_id` del JWT; **nunca** del cuerpo |
| `Name` | string | Obligatorio, máx. 100. Único por empresa entre las rutas activas (sin distinguir mayúsculas) |
| `VehicleId` | Guid? | Vehículo de Fleet asignado |
| `DriverId` | Guid? | Usuario de Tenants con rol Driver asignado (su `sub`) |
| `Stops` | lista | Entre 2 y 50 paradas. El orden es el de la lista enviada; el servidor numera `Order` desde 1 |
| `DeletedAt` | DateTimeOffset? | Baja lógica |
| `Version` | uint | Versión de la fila (`xmin`). El detalle la devuelve; la edición y la asignación pueden enviarla y, si la ruta cambió desde entonces, reciben 409 |

**Stop** (tabla `route_stops`): `Id` (Guid; al editar, una parada enviada con su `Id` lo conserva para no romper los pasajeros asignados a ella), `Order` (1..n), `Name` (obligatorio, máx. 100), `Latitude` (−90..90), `Longitude` (−180..180),
`ScheduledTime` (opcional, hora del día).

Errores: 400 con `ValidationProblemDetails` (claves `Name`, `Stops`, `Stops[i].Name`, `Stops[i].Latitude`, `Stops[i].Longitude`),
404 si no existe o es de otra empresa, 409 si el nombre está repetido.

## Criterios de aceptación

**CA-1. Alta de una ruta con paradas**
- Dado un usuario de oficina de la empresa A
- Cuando da de alta la ruta "Colegio – mañana" con tres paradas
- Entonces recibe 201 con la ruta, las paradas numeradas 1, 2 y 3 en el orden enviado, sin vehículo ni conductor, y una cabecera `Location` a su detalle

**CA-2. Validación**
- Dado un usuario de oficina
- Cuando da de alta una ruta sin nombre o con menos de 2 paradas, o con una parada sin nombre o sin coordenadas o con coordenadas fuera de rango
- Entonces recibe 400 con un error por cada campo inválido y no se crea nada

**CA-3. Listado de la empresa**
- Dado que la empresa A tiene dos rutas activas y una dada de baja
- Cuando un usuario de oficina de A pide el listado
- Entonces recibe las dos activas ordenadas por nombre, con su número de paradas

**CA-4. Edición: renombrar y reordenar paradas**
- Dada una ruta de A con paradas P1, P2, P3
- Cuando se edita con nombre nuevo y paradas P3, P1 (P2 eliminada)
- Entonces recibe 200, y el detalle devuelve el nombre nuevo y solo P3 (orden 1) y P1 (orden 2), que conservan su `Id`
- Y si dos personas editan la misma ruta a la vez, una recibe 200 y la otra 409 (concurrencia optimista), nunca 500
- Y una edición enviada con una `version` antigua recibe 409 y no pisa el cambio anterior

**CA-5. Baja**
- Dada una ruta de A
- Cuando se da de baja
- Entonces recibe 204, ya no sale en el listado y su detalle da 404
- Y una baja simultánea a una edición nunca da 500

**CA-6. Nombre único por empresa**
- Dado que A ya tiene la ruta activa "Colegio – mañana"
- Cuando da de alta (o renombra otra a) "colegio – MAÑANA"
- Entonces recibe 409; en otra empresa el mismo nombre sí se permite

**CA-7. Asignación de vehículo y conductor**
- Dada una ruta de A
- Cuando la oficina le asigna un vehículo y un conductor
- Entonces recibe 200 con ambos, el detalle y el listado los reflejan, y enviando `null` se quitan
- Y un Id vacío (`00000000-…`) recibe 400

**CA-8. Aislamiento multiempresa**
- Dada una ruta de la empresa A
- Cuando un usuario de B pide su detalle, la edita, la asigna o la da de baja
- Entonces recibe 404 en todos los casos, la ruta de A sigue intacta y el listado de B no la incluye

**CA-9. El TenantId del cliente se ignora**
- Dado un usuario de A
- Cuando da de alta una ruta enviando `tenantId` de B en el cuerpo
- Entonces la ruta queda en A

**CA-10. Seguridad por rol**
- Dado un usuario sin autenticar, entonces cualquier endpoint de rutas devuelve 401
- Y un usuario con rol Driver, sin claim `tenant_id` o con un `tenant_id` que no es un Guid, recibe 403

## Fuera de alcance

- Comprobar que el vehículo y el conductor existen en la empresa: se añade cuando Fleet y Tenants publiquen sus consultas
  en `.Contracts` (el módulo Routes solo podrá usar esas interfaces). Hasta entonces se guardan los Ids tal cual.
- Pasajeros, viajes y registro de subida/bajada (spec 004). Posiciones GPS y mapa (spec 005).
- Calendario (qué días se hace la ruta) y cálculo de recorrido por carretera.
