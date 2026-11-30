# Spec 01 · Tenants: empresas, usuarios y JWT

- **Estado:** Implementada (aprobada el 30/11/2026)
- **Módulo:** Tenants (+ mecanismo transversal de aislamiento en `SharedKernel`)
- **Rama:** feature/tenants
- **Tests:** `tests/FleetFlow.IntegrationTests/Tenants/`, `tests/Modules/FleetFlow.Modules.Tenants.UnitTests/`, `tests/FleetFlow.ArchitectureTests/TenantFilterTests.cs`
- **Origen:** copia de la spec aprobada en Claude Docs ("Spec 01 · Tenants: empresas, usuarios y JWT").

## Contexto y alcance

El módulo Tenants da de alta empresas y usuarios, emite el JWT y garantiza que ninguna empresa ve datos de otra.
Es la base de la Fase 1: Fleet y los demás módulos dependen de él.

Esta spec cubre:

- Registro de una empresa junto con su primer usuario administrador.
- Login con email y contraseña, que devuelve un JWT con empresa y rol.
- Gestión de usuarios dentro de la empresa (crear y listar).
- El mecanismo transversal de aislamiento entre empresas, que reutilizarán Fleet, Routes y Billing.

## Decisiones técnicas

Una sola base de datos compartida, con columna `TenantId` en cada entidad de empresa y un filtro global de EF Core.
Es lo más simple que llega a tiempo y escala bien para pymes.

| Tema | Decisión | Motivo |
|---|---|---|
| Modelo multiempresa | BD compartida, columna `TenantId` (Guid) y esquema `tenants` para el módulo | Una sola migración por módulo y sin gestión de conexiones por empresa |
| Aislamiento en lectura | `HasQueryFilter(e => e.TenantId == _tenantContext.TenantId)` en toda entidad que implemente `ITenantOwned` | El filtro no depende de que cada consulta se acuerde de filtrar |
| Aislamiento en escritura | Un interceptor `SaveChanges` asigna `TenantId` desde el contexto al añadir y rechaza cambiarlo después | El cliente nunca envía `TenantId` |
| Origen del tenant | Claim `tenant_id` del JWT, leído por `ITenantContext` (en `SharedKernel`) | Fuente única y firmada |
| Identidad | ASP.NET Core Identity (`IdentityUser<Guid>`) para hash y validación de contraseña | Sin reinventar criptografía |
| Token | JWT HS256, 60 minutos, sin refresh token en el MVP | Suficiente para la demo |
| Claims | `sub`, `email`, `tenant_id`, `role` | Lo mínimo para autorizar |
| Roles del MVP | `Admin`, `Office`, `Driver` | `Family` queda fuera del MVP |
| Errores | `ProblemDetails` (RFC 9457) en todos los 4xx | Formato estándar y fácil de testear |
| Contraseña | Mínimo 8 caracteres, al menos una mayúscula, una minúscula y un dígito | Política de Identity ajustada |

## Endpoints

Seis endpoints bajo `/api`, con Minimal APIs agrupadas por módulo.

| Método y ruta | Quién | Cuerpo | Respuesta OK |
|---|---|---|---|
| `POST /api/tenants` | Anónimo | `{ companyName, taxId, adminEmail, adminPassword, adminFullName }` | `201` con `{ tenantId, adminUserId }` |
| `POST /api/auth/login` | Anónimo | `{ email, password }` | `200` con `{ accessToken, expiresAt }` |
| `GET /api/me` | Autenticado | (vacío) | `200` con `{ userId, email, fullName, role, tenantId, companyName }` |
| `POST /api/users` | `Admin` | `{ email, password, fullName, role }` | `201` con `{ userId }` y cabecera `Location` |
| `GET /api/users` | `Admin`, `Office` | (vacío) | `200` con la lista de usuarios de su empresa |
| `GET /api/users/{id}` | `Admin`, `Office` | (vacío) | `200` con el usuario |

`taxId` es el CIF y es único en toda la plataforma. El email de usuario también es único en toda la plataforma, porque el login no pide empresa.

## Criterios de aceptación

Son 16 criterios. Cada uno se convierte en al menos un test, y la spec está terminada cuando todos pasan en CI.

### Registro de empresa

**CA-01. Registro correcto**
- Dado un CIF y un email no registrados
- Cuando envío `POST /api/tenants` con datos válidos
- Entonces recibo `201`, se crea la empresa y su usuario tiene rol `Admin`

**CA-02. CIF duplicado**
- Dada una empresa con CIF `B12345678`
- Cuando registro otra con el mismo CIF
- Entonces recibo `409` con `ProblemDetails` y no se crea nada

**CA-03. Email duplicado**
- Dado un usuario con email `ana@acme.es`
- Cuando registro una empresa con ese email de admin
- Entonces recibo `409` y no se crea la empresa

**CA-04. Datos no válidos**
- Dado un cuerpo sin `companyName`, con un email mal formado o una contraseña que no cumple la política
- Cuando envío `POST /api/tenants`
- Entonces recibo `400` con los errores por campo

### Login y token

**CA-05. Login correcto**
- Dado un usuario registrado
- Cuando envío email y contraseña correctos
- Entonces recibo `200` y un JWT con los claims `sub`, `tenant_id` y `role`, que caduca a los 60 minutos

**CA-06. Credenciales erróneas**
- Dado un email inexistente o una contraseña incorrecta
- Cuando hago login
- Entonces recibo `401` con el mismo mensaje en ambos casos

**CA-07. Sin token**
- Dada una petición sin cabecera `Authorization`
- Cuando llamo a `GET /api/me`
- Entonces recibo `401`

**CA-08. Token caducado o manipulado**
- Dado un JWT caducado o con la firma alterada
- Cuando llamo a cualquier endpoint protegido
- Entonces recibo `401`

**CA-09. Perfil propio**
- Dado un usuario autenticado
- Cuando llamo a `GET /api/me`
- Entonces recibo sus datos con el nombre de su empresa

### Usuarios y roles

**CA-10. Admin crea usuario**
- Dado un `Admin` de la empresa A
- Cuando crea un usuario con rol `Driver`
- Entonces recibe `201` y ese usuario pertenece a la empresa A

**CA-11. Solo Admin crea usuarios**
- Dado un usuario `Office` o `Driver`
- Cuando llama a `POST /api/users`
- Entonces recibe `403`

**CA-12. Driver no lista usuarios**
- Dado un usuario `Driver`
- Cuando llama a `GET /api/users`
- Entonces recibe `403`

**CA-13. Rol no válido**
- Dado un `Admin`
- Cuando crea un usuario con rol `SuperAdmin`
- Entonces recibe `400`

### Aislamiento entre empresas

**CA-14. Listado aislado**
- Dadas las empresas A (3 usuarios) y B (2 usuarios)
- Cuando un `Admin` de A llama a `GET /api/users`
- Entonces recibe exactamente los 3 usuarios de A

**CA-15. Acceso directo a otra empresa**
- Dado el id de un usuario de B
- Cuando un `Admin` de A llama a `GET /api/users/{id}`
- Entonces recibe `404` y no `403`, para no revelar que existe

**CA-16. TenantId no manipulable**
- Dado un `Admin` de A
- Cuando crea un usuario enviando un `tenantId` de B en el cuerpo
- Entonces el campo se ignora y el usuario queda en A

## Tests

Casi todo es integración con Testcontainers, porque el riesgo está en el aislamiento real contra PostgreSQL.

| Criterio | Proyecto | Test |
|---|---|---|
| CA-01 a CA-04 | `FleetFlow.IntegrationTests` | `TenantRegistrationTests` (un test por criterio) |
| CA-04 (formato CIF) | `FleetFlow.Modules.Tenants.UnitTests` | `TaxIdTests` con `[Theory]` de CIF válidos y no válidos |
| CA-05 a CA-09 | `FleetFlow.IntegrationTests` | `AuthTests` |
| CA-10 a CA-13 | `FleetFlow.IntegrationTests` | `UserManagementTests` |
| CA-14 a CA-16 | `FleetFlow.IntegrationTests` | `TenantIsolationTests` |
| Transversal | `FleetFlow.ArchitectureTests` | `TenantFilterTests`: toda entidad `ITenantOwned` tiene filtro global |

El test transversal se repetirá para el `DbContext` de cada módulo (Fleet, Routes, Billing).

## Fuera de alcance

Refresh tokens, recuperación de contraseña, confirmación de email, rol `Family`, editar y desactivar usuarios,
y un superadministrador de plataforma.

## Notas para la implementación

- El login busca el usuario sin empresa en contexto, así que esa consulta concreta usa `IgnoreQueryFilters()`. Debe ser el único sitio del módulo que lo haga.
- En el entorno `Testing` la API aplica las migraciones al arrancar, para que Testcontainers parta de una base vacía.
- `Program` necesita `public partial class Program;` al final para que `WebApplicationFactory<Program>` lo vea.
- La clave JWT nunca va en `appsettings.json`: en local con user-secrets o parámetro de Aspire, y en CI como secreto.

## Decisiones por defecto (aceptadas el 30/11)

- El registro de empresa es público (`POST /api/tenants` anónimo). Para la demo se añaden además datos semilla.
- El email de usuario es único en toda la plataforma.
- Los roles van en inglés en el código (`Admin`, `Office`, `Driver`) y en español en la interfaz.
