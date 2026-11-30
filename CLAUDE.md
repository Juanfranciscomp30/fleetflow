# CLAUDE.md · FleetFlow

Instrucciones para Claude Code (y para cualquier persona) que trabaje en este repositorio.
Responde y documenta **en español**. Código, nombres de tipos y commits técnicos pueden ir en inglés; specs y README en español.

## Qué es

FleetFlow es una plataforma SaaS multiempresa para pymes de transporte (escolar, de trabajadores, excursiones):
rutas, flota, pasajeros, incidencias y facturación. La IA **no** forma parte del producto: es la forma de desarrollarlo.

## Stack

- .NET 10 (SDK fijado en `global.json`), ASP.NET Core Minimal APIs.
- Monolito modular con Clean Architecture. Versiones NuGet centralizadas en `Directory.Packages.props`.
- EF Core + PostgreSQL (un esquema por módulo), Redis, SignalR, Hangfire, patrón Outbox para eventos entre módulos.
- ASP.NET Identity + JWT con roles (admin, oficina, conductor, familia/cliente).
- xUnit + Testcontainers + NetArchTest. OpenTelemetry vía `FleetFlow.ServiceDefaults`.
- .NET Aspire 17 (`src/FleetFlow.AppHost`) para desarrollo local; Docker + GitHub Actions.
- Angular + Leaflet + @microsoft/signalr en `frontend/` (pendiente).

## Prohibido

- **MediatR, AutoMapper, MassTransit** (licencia comercial). Usa handlers propios, mapeo manual (métodos `ToDto()` / extensiones) y el Outbox propio.
- Referenciar el proyecto de implementación de otro módulo (ver reglas).
- Saltarse los tests de arquitectura, desactivar `TreatWarningsAsErrors` o añadir versiones en los `.csproj`.

## Estructura

```
src/
  FleetFlow.AppHost/            Orquestación Aspire (PostgreSQL, Redis, API)
  FleetFlow.ServiceDefaults/    OpenTelemetry, health checks (/health, /alive), resiliencia
  FleetFlow.Api/                Host: compone los módulos (ModuleRegistration.cs)
  BuildingBlocks/FleetFlow.SharedKernel/   Tipos transversales (IModule, Result, Entity...). No conoce módulos.
  Modules/{Tenants,Fleet,Routes,Billing,Notifications}/
    FleetFlow.Modules.X/            Implementación privada del módulo
    FleetFlow.Modules.X.Contracts/  API pública: DTOs, eventos de integración, interfaces
tests/
  FleetFlow.ArchitectureTests/  Reglas de dependencia (NetArchTest)
  FleetFlow.IntegrationTests/   (por crear) WebApplicationFactory + Testcontainers
  Modules/*.UnitTests/          (por crear) un proyecto por módulo
docs/specs/                     Specs numeradas con criterios de aceptación
```

## Reglas de arquitectura (las comprueban los tests)

1. Un módulo solo puede referenciar **el `.Contracts` de otro módulo**, nunca su implementación (spec 000).
2. Los `.Contracts` no dependen de ninguna implementación.
3. El `SharedKernel` no depende de ningún módulo.
4. Cada módulo implementa `IModule` (registro de servicios + endpoints bajo `/api/{modulo}`) y se añade a mano en `FleetFlow.Api/ModuleRegistration.cs`.
5. Al crear un módulo nuevo, añádelo también a `tests/FleetFlow.ArchitectureTests/Modules.cs`.
6. Datos multiempresa: toda entidad de negocio lleva `TenantId` y se filtra con query filters globales de EF Core. Nunca se confía en un `TenantId` enviado por el cliente: sale del JWT.
7. Persistencia: cada módulo tiene su `DbContext` y su esquema de PostgreSQL (`tenants`, `fleet`, `routes`, `billing`, `notifications`).
8. Comunicación entre módulos: síncrona mediante interfaces de `.Contracts`; asíncrona mediante eventos de integración por Outbox.

## Flujo de trabajo (SDD → TDD)

Cada funcionalidad sigue siempre estos pasos y **Juanfran revisa y decide** en cada uno:

1. **Spec**: crea `docs/specs/NNN-nombre.md` a partir de `docs/specs/_plantilla.md`, con criterios de aceptación Dado/Cuando/Entonces numerados (CA-1, CA-2...). Se aprueba antes de escribir código.
2. **Tests en rojo**: un test por criterio, nombrado `CAn_descripcion`. Ejecuta `dotnet test` y comprueba que fallan por el motivo correcto. Commit `test(...): ... (ROJO)`.
3. **Implementación** mínima para ponerlos en verde, sin tocar los tests salvo error en ellos (y entonces se explica).
4. **Revisión**: `dotnet build` sin warnings, `dotnet test` en verde, spec marcada como Implementada.
5. **PR** contra `main` con enlace a la spec; CI en verde antes de fusionar.

## Ramas y commits

- `main` siempre en verde. Todo cambio entra por PR desde `feature/<modulo>-<tema>` (ej. `feature/tenants-jwt`, `feature/fleet-vehiculos`).
- Commits convencionales en español: `feat(fleet): ...`, `test(tenants): ... (ROJO)`, `fix(...)`, `docs(...)`, `chore(...)`.
- Trabajo en paralelo con `git worktree`: un worktree por rama, sin tocar archivos de otro módulo salvo `ModuleRegistration.cs` y `Directory.Packages.props` (resolver conflictos al rebasar).

## Comandos

```powershell
dotnet build FleetFlow.slnx
dotnet test FleetFlow.slnx
dotnet run --project src/FleetFlow.AppHost      # Aspire: dashboard + PostgreSQL + Redis + API
docker compose up --build                        # alternativa sin Aspire: API en http://localhost:8080
```

Requisitos: SDK .NET 10 y Docker Desktop en marcha.
