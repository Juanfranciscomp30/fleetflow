# Spec 013 · Autenticación de los módulos a través de Tenants

- **Estado:** Implementada
- **Módulo:** Fleet, Routes, Incidents, Billing (+ `SharedKernel`)
- **Rama:** feature/modulos-auth-tenants
- **Tests:** `tests/FleetFlow.ArchitectureTests/AuthenticationRulesTests.cs`, `tests/FleetFlow.IntegrationTests/Modules/RealJwtAccessTests.cs`

## Contexto

Fleet, Routes, Incidents y Billing se escribieron antes de que Tenants estuviera en `main`, así que cada uno trae su propia autenticación provisional:
un `HttpTenantContext` que lee el claim `tenant_id`, un `NoAuthenticationHandler` para que los 401 no acaben en 500 y sus propias constantes de rol (`FleetRoles`, `RoutesRoles`...).
Ahora que Tenants emite el JWT y el `SharedKernel` tiene `TenantContext`, ese código sobra y puede desincronizarse (por ejemplo, `TenantContext` acepta un `tenant_id` vacío y los módulos no).

## Decisiones técnicas

| Tema | Decisión |
|---|---|
| Empresa de la petición | Solo `SharedKernel.MultiTenancy.TenantContext` (registrado por el host con `AddTenantContext`). Un `tenant_id` con `Guid.Empty` cuenta como "sin empresa" |
| Política "con empresa" | Extensión `RequireTenant()` en `SharedKernel` sobre `AuthorizationPolicyBuilder`, que usan todas las políticas de los módulos |
| Roles | Constantes de `FleetFlow.Modules.Tenants.Contracts.Roles`; se borran `FleetRoles`, `RoutesRoles`, `IncidentsRoles` y `BillingRoles` |
| Claims | `FleetFlowClaims` de `Tenants.Contracts` (por ejemplo `sub` en el `CurrentUser` de Incidents) |
| Esquema de autenticación | Solo el JWT de Tenants; se borran los `NoAuthenticationHandler` |

## Criterios de aceptación

**CA-1. Un único contexto de empresa**
- Dado el código de los módulos
- Cuando se buscan implementaciones de `ITenantContext`
- Entonces no hay ninguna fuera del `SharedKernel`

**CA-2. Un único esquema de autenticación**
- Dado el código de los módulos
- Cuando se buscan subclases de `AuthenticationHandler<>`
- Entonces no hay ninguna

**CA-3. Roles desde Tenants.Contracts**
- Dado el código de los módulos
- Cuando se buscan clases estáticas propias con constantes de rol (`*Roles`)
- Entonces solo existe `Tenants.Contracts.Roles`

**CA-4. tenant_id vacío**
- Dado un usuario con `tenant_id = 00000000-0000-0000-0000-000000000000`
- Cuando se lee `ITenantContext.TenantId`
- Entonces es `null`

**CA-5. El JWT real abre los módulos**
- Dado un Admin recién registrado con `POST /api/tenants` y su JWT de `POST /api/auth/login`
- Cuando llama a `GET /api/fleet/vehicles`, `GET /api/routes`, `GET /api/incidents` y `GET /api/billing/invoices`
- Entonces recibe `200` en todos

**CA-6. Permisos del conductor con el JWT real**
- Dado un `Driver` creado por ese Admin
- Cuando llama a `GET /api/fleet/vehicles` y a `GET /api/incidents`
- Entonces recibe `403` y `200`

**CA-7. Sin token**
- Dada una petición sin `Authorization`
- Cuando llama a cualquiera de esos endpoints
- Entonces recibe `401` (y no `500`)

Los tests de integración existentes de cada módulo (con su `TestAuthHandler`) siguen en verde sin cambios.

## Fuera de alcance

- Unificar los dos Outbox (el de `SharedKernel` y el de Incidents).
- Cambios en el JWT o en los endpoints de Tenants.
