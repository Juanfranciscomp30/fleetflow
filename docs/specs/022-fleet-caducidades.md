# Spec 022 · Caducidades de vehículos y conductores

- **Estado:** Implementada (PR #34, #36 y #37)
- **Módulo:** Fleet, Notifications, Frontend
- **Rama:** feature/fleet-caducidades
- **Tests:** `tests/Modules/FleetFlow.Modules.Fleet.IntegrationTests/ComplianceDocumentsEndpointsTests.cs` (CA-1 a CA-5, CA-7), `tests/Modules/FleetFlow.Modules.Fleet.IntegrationTests/ComplianceRemindersTests.cs` (CA-6), `frontend/src/app/fleet/documents/vehicle-documents.spec.ts`, `frontend/src/app/fleet/vehicles/vehicles-page.documents.spec.ts` y `frontend/src/app/home/home-page.documents.spec.ts` (CA-8)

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

## Decisiones de implementación

Tomadas sin esperar a Juanfran (de viaje); todas revisables.

| Tema | Decisión | Motivo |
|---|---|---|
| Endpoints extra | `GET /api/fleet/documents/{id}` (Admin, Office) y filtro opcional `vehicleId` en el listado | CA-7 habla de "ver" un documento; la ficha del vehículo pide solo los suyos |
| Estado `status` no válido | 400 con error en `status` | Un filtro mal escrito no debe devolver todo como si nada |
| Caduca hoy | `Expiring` con `daysLeft = 0` | El documento vale hasta el final del día de caducidad |
| Edición | El PUT recibe el mismo cuerpo que el alta y vuelve a validar titular y duplicado | Renovar = cambiar la fecha; corregir un tipo o titular mal puesto también se permite |
| Titular | El vehículo debe ser activo de la empresa; el conductor, un usuario con rol `Driver` de la empresa. Si no, 400 en `VehicleId` / `DriverUserId` | Aislamiento (CA-7) sin revelar si existe en otra empresa |
| Vehículo dado de baja | Sus documentos se dan de baja con él (y, por si acaso, los de un vehículo inactivo no se ven ni se editan) | Un autocar dado de baja no sale |
| Conductor que cambia de rol | Su documento se puede seguir renovando o dar de baja; para asignar uno nuevo, el usuario debe ser `Driver` | No dejar documentos bloqueados |
| Usuarios de otra empresa | Nuevo contrato `ITenantUserDirectory` en `Tenants.Contracts` (buscar usuario de la empresa actual y listar por rol de una empresa dada, abriendo un scope con esa empresa) y `ITenantDirectory.ListIdsAsync` para recorrer empresas | Fleet y Notifications solo pueden usar el `.Contracts` de Tenants; nunca `IgnoreQueryFilters` |
| Aviso diario | Job `fleet:compliance-reminders` (`0 7 * * *`, Europe/Madrid) → un evento `ComplianceDocumentsExpiringIntegrationEvent` por empresa en el Outbox de Fleet → Notifications envía un correo a cada Admin | Comunicación asíncrona entre módulos por Outbox (CLAUDE.md) |
| Idempotencia del aviso | El Id del evento se deriva de empresa + día: si Hangfire repite el job, el Outbox rechaza el duplicado | Nunca dos correos del mismo día |
| Correo | Un único envío con todos los Admin en copia oculta (CCO), con tipo, referencia, titular (matrícula o nombre del conductor), días y fecha | Cada Admin recibe un correo; no ven las direcciones de los demás, y si el SMTP falla el reintento no duplica a nadie |
| Reintentos del job | Como mucho 3 reintentos de Hangfire; relanzar el job rearma en el Outbox el aviso del día que agotó sus intentos | Un reintento no cruza la medianoche y un SMTP caído no hace perder el aviso |
| Entrega | Tres PR: CRUD (CA-1 a CA-5 y CA-7), aviso diario (CA-6) y frontend (CA-8) | Ninguna PR pasa de 1.500 líneas cambiadas (regla de revisión) |
| Unicidad | Dos índices únicos parciales (vehículo y conductor) sobre documentos activos + `CHECK` de un solo titular | La base de datos garantiza la regla aunque haya dos altas a la vez |
| Frontend | En Flota, cada fila tiene el botón "Documentos", que abre la ficha del vehículo con sus chips (rojo "Caducado", ámbar "Caduca en N días"/"Caduca hoy", verde "Al día"), alta, renovación y baja. El panel de inicio suma el indicador "Documentos por renovar", que enlaza a Flota | CA-8. Los tests de la spec 017 se actualizaron para contar el quinto indicador |
| Indicador del panel | Cuenta todos los documentos `Expired` + `Expiring` de la empresa, también los de conductores, como dice CA-8; enlaza a Flota | Mientras no haya pantalla de conductores, sus documentos se gestionan por API |
| Pantallas de conductores | Sin pantalla en esta entrega: la API (`POST` con `DriverUserId`, `GET /mine`) ya está lista | Los CA solo piden la ficha del vehículo y el panel; se propone una spec aparte |

## Fuera de alcance

Subir el PDF del documento, bloquear viajes con papeles caducados, mantenimiento preventivo por kilómetros,
recordatorios por SMS, calendario de citas de ITV.
