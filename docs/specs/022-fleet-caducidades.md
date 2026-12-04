# Spec 022 · Caducidades de vehículos y conductores

- **Estado:** Propuesta (pendiente de que Juanfran la apruebe)
- **Módulo:** Fleet, Notifications, Frontend
- **Rama:** feature/fleet-caducidades
- **Tests:** por definir al aprobarla

## Contexto

Un autocar con la ITV o el seguro caducados no puede salir, y un conductor con el carnet D o el CAP caducados no puede
conducir. Hoy las pymes lo llevan en un Excel o en la cabeza. Los comparadores españoles ponen los avisos de caducidad
como función básica (ver el estudio de mercado del 04/12/2026) y FleetFlow no los tiene: la spec 002 los dejó fuera.

Roles: Admin y Office gestionan los documentos y ven el semáforo. El conductor ve los suyos.

## Suposiciones (decididas sin esperar; revisables)

| Tema | Decisión | Motivo |
|---|---|---|
| Dónde vive | Módulo Fleet, entidad `ComplianceDocument` para vehículo o conductor | Los conductores son usuarios de Tenants; Fleet guarda solo su `UserId` |
| Tipos | Vehículo: `Itv`, `Insurance`, `Tachograph`. Conductor: `DrivingLicence`, `Cap`, `TachographCard`, `MedicalCheck` | Los papeles que paran un autocar en España |
| Semáforo | Caducado (rojo), caduca en 30 días o menos (ámbar), al día (verde) | Margen típico para pedir cita |
| Avisos | Job diario de Hangfire a las 07:00 (Madrid): un correo por empresa a sus Admin con lo que caduca en 30, 7 y 0 días | Un resumen, no un correo por documento |
| Archivo adjunto | Fuera de alcance | Primero la fecha; el PDF del documento después |
| Bloqueo | Solo aviso: no se impide iniciar un viaje | Bloquear necesita reglas de negocio que Juanfran debe decidir |

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/fleet/documents?status=Expiring | Admin, Office | Documentos de la empresa con su estado; filtro opcional `Expired`, `Expiring`, `Ok` |
| POST | /api/fleet/documents | Admin, Office | Alta. 201 + `Location` |
| PUT | /api/fleet/documents/{id} | Admin, Office | Edición (renovación: nueva fecha) |
| DELETE | /api/fleet/documents/{id} | Admin, Office | Baja lógica. 204 |
| GET | /api/fleet/documents/mine | Driver | Sus documentos de conductor |

**ComplianceDocument** (esquema `fleet`, tabla `compliance_documents`): `Id`, `TenantId`, `Type`, `VehicleId?`, `DriverUserId?`
(exactamente uno de los dos, según el tipo), `Reference` (opcional, máx. 50), `ExpiresOn` (DateOnly, obligatoria), `DeletedAt`.
`Status` se calcula con la fecha de hoy en Madrid, no se guarda. Como mucho un documento activo por tipo y vehículo o conductor (409).

## Criterios de aceptación

**CA-1. Alta de la ITV de un vehículo**
- Dado un vehículo de la empresa A
- Cuando la oficina da de alta su ITV con caducidad dentro de 20 días
- Entonces recibe 201 y el documento sale con estado `Expiring`

**CA-2. Validación**
- Cuando se da de alta un tipo de vehículo sin `VehicleId`, un tipo de conductor sin `DriverUserId`, o sin `ExpiresOn`
- Entonces recibe 400 con un error por campo

**CA-3. Estados**
- Dados documentos que caducan ayer, dentro de 30 días y dentro de 31 días
- Entonces sus estados son `Expired`, `Expiring` y `Ok`

**CA-4. Duplicado**
- Dado un vehículo con ITV activa, cuando se da de alta otra ITV para él, entonces 409; se renueva editando la fecha

**CA-5. El conductor ve los suyos**
- Dado un conductor con carnet y CAP, cuando pide `/mine`, entonces recibe solo los suyos; en `/api/fleet/documents` recibe 403

**CA-6. Aviso diario**
- Dado un documento que caduca dentro de 7 días
- Cuando corre el job diario
- Entonces los Admin de su empresa reciben un único correo que lo incluye; si nada caduca en 30, 7 o 0 días, no se envía correo

**CA-7. Aislamiento multiempresa**
- Un usuario de la empresa B recibe 404 al ver o editar un documento de A, y no puede asociar uno a un vehículo de A

**CA-8. Pantalla y panel de inicio**
- Dado documentos caducados o por caducar
- Entonces la ficha del vehículo muestra sus documentos con chip rojo, ámbar o verde
- Y el panel de inicio (spec 017) suma el indicador "Documentos por renovar" con el número de `Expired` + `Expiring`

## Fuera de alcance

Subir el PDF del documento, bloquear viajes con papeles caducados, mantenimiento preventivo por kilómetros,
recordatorios por SMS, calendario de citas de ITV.
