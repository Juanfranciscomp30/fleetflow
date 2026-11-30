# Spec 002 · CRUD de vehículos por empresa

- **Estado:** Implementada
- **Módulo:** Fleet
- **Rama:** feature/fleet-vehicles
- **Tests:** `tests/Modules/FleetFlow.Modules.Fleet.IntegrationTests/VehiclesEndpointsTests.cs` (CA-1 a CA-11) y `frontend/src/app/fleet/vehicles/*.spec.ts` (CA-12)

## Contexto

La oficina de una empresa de transporte necesita tener su flota dada de alta para poder asignar vehículos a rutas (Fase 2).
Hoy la flota está en un Excel. Esta spec cubre el alta, listado, consulta, edición y baja de vehículos,
siempre dentro de la empresa del usuario: una empresa nunca ve ni toca los vehículos de otra.

Roles: **admin** y **oficina** gestionan la flota. **conductor** y **familia** no tienen acceso a estos endpoints.
En el código y en el JWT (claim `role`) los roles se llaman `Admin`, `Office`, `Driver`... (spec de Tenants).

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/fleet/vehicles | admin, oficina | Lista los vehículos activos de la empresa, ordenados por matrícula |
| GET | /api/fleet/vehicles/{id} | admin, oficina | Detalle de un vehículo |
| POST | /api/fleet/vehicles | admin, oficina | Alta. 201 + cabecera `Location` |
| PUT | /api/fleet/vehicles/{id} | admin, oficina | Edición completa |
| DELETE | /api/fleet/vehicles/{id} | admin, oficina | Baja (lógica). 204 |

**Vehicle** (esquema `fleet`, tabla `vehicles`):

| Campo | Tipo | Reglas |
|---|---|---|
| `Id` | Guid | Lo genera el servidor |
| `TenantId` | Guid | Sale del claim `tenant_id` del JWT; **nunca** del cuerpo de la petición |
| `Plate` (matrícula) | string | Obligatoria, 4–15 caracteres alfanuméricos. Se normaliza: mayúsculas, sin espacios ni guiones (`1234-abc` → `1234ABC`). Única por empresa entre los vehículos activos |
| `Brand` (marca) | string | Obligatoria, máx. 50 |
| `Model` (modelo) | string | Obligatorio, máx. 50 |
| `Seats` (plazas) | int | Entre 1 y 90 |
| `DeletedAt` | DateTimeOffset? | Se rellena en la baja. Los vehículos dados de baja no aparecen en ningún endpoint |

La baja es lógica para conservar el histórico cuando haya rutas y viajes asociados (Fase 2).
Errores: 400 con `ValidationProblemDetails` (un error por campo), 404 si no existe o es de otra empresa, 409 si la matrícula está repetida.

## Criterios de aceptación

**CA-1. Alta de un vehículo**
- Dado un usuario de oficina de la empresa A
- Cuando da de alta un vehículo con matrícula `1234-abc`, marca, modelo y 55 plazas
- Entonces recibe 201 con el vehículo creado, la matrícula normalizada `1234ABC` y una cabecera `Location` que apunta a su detalle

**CA-2. Validación de datos**
- Dado un usuario de oficina de la empresa A
- Cuando da de alta un vehículo sin matrícula, sin marca, sin modelo o con 0 plazas
- Entonces recibe 400 con un error por cada campo inválido y no se crea nada

**CA-3. Listado de la empresa**
- Dado que la empresa A tiene dos vehículos activos y uno dado de baja
- Cuando un usuario de oficina de A pide el listado
- Entonces recibe los dos activos ordenados por matrícula

**CA-4. Edición de un vehículo**
- Dado un vehículo de la empresa A
- Cuando un usuario de oficina de A cambia su marca, modelo y plazas
- Entonces recibe 200 con los datos nuevos y el detalle posterior los devuelve

**CA-5. Baja de un vehículo**
- Dado un vehículo de la empresa A
- Cuando un usuario de oficina de A lo da de baja
- Entonces recibe 204, ya no aparece en el listado y su detalle devuelve 404

**CA-6. Matrícula única por empresa**
- Dado que la empresa A ya tiene un vehículo activo con matrícula `1234ABC`
- Cuando un usuario de A da de alta otro (o edita otro) con matrícula `1234 abc`
- Entonces recibe 409 y no se guarda el cambio

**CA-7. La misma matrícula en otra empresa sí se permite**
- Dado que la empresa A tiene un vehículo con matrícula `1234ABC`
- Cuando un usuario de la empresa B da de alta un vehículo con la misma matrícula
- Entonces recibe 201

**CA-8. Una matrícula dada de baja se puede reutilizar**
- Dado que la empresa A dio de baja el vehículo `1234ABC`
- Cuando da de alta otro vehículo con `1234ABC`
- Entonces recibe 201

**CA-9. Aislamiento multiempresa**
- Dado un vehículo de la empresa A
- Cuando un usuario de la empresa B pide su detalle, lo edita o lo da de baja
- Entonces recibe 404 en los tres casos, y el vehículo de A sigue intacto
- Y el listado de B no incluye vehículos de A

**CA-10. El TenantId del cliente se ignora**
- Dado un usuario de la empresa A
- Cuando da de alta un vehículo enviando `tenantId` de la empresa B en el cuerpo
- Entonces el vehículo queda en la empresa A

**CA-11. Seguridad por rol**
- Dado un usuario sin autenticar
- Cuando llama a cualquier endpoint de vehículos
- Entonces recibe 401
- Y un usuario con rol conductor, o sin claim `tenant_id`, recibe 403

**CA-12. Listado en Angular**
- Dado un usuario de oficina en el frontend
- Cuando abre la pantalla de Flota
- Entonces ve una tabla con matrícula, marca, modelo y plazas de los vehículos de su empresa, y puede dar de alta, editar y dar de baja desde ella
- (Se comprueba con tests unitarios del componente y del servicio en Angular.)

## Fuera de alcance

- Conductores (spec propia), documentación del vehículo (ITV, seguro), mantenimiento y GPS.
- Paginación y búsqueda del listado: una pyme tiene decenas de vehículos, no miles.
- Login real en Angular: llega con la spec de Tenants; mientras tanto el frontend usa el token que se le configure.
- Reactivar un vehículo dado de baja.
