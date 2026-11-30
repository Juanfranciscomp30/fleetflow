# FleetFlow

[![CI](https://github.com/Juanfranciscomp30/fleetflow/actions/workflows/ci.yml/badge.svg)](https://github.com/Juanfranciscomp30/fleetflow/actions/workflows/ci.yml)

**Plataforma SaaS multiempresa para pymes de transporte**: rutas, flota, pasajeros, incidencias y facturación en un solo sitio.

> 🚧 Demo desplegada: *pendiente* (se publicará aquí el enlace).

## Qué problema resuelve

Una empresa de transporte escolar o de trabajadores suele gestionar rutas en Excel, incidencias por WhatsApp y facturas a mano.
FleetFlow lo centraliza:

| Rol | Qué hace en FleetFlow |
|---|---|
| **Administrador** | Da de alta la empresa, usuarios, vehículos y conductores |
| **Oficina** | Diseña rutas y paradas, asigna pasajeros, sigue las incidencias y la facturación |
| **Conductor** | Marca quién sube y baja en cada parada y reporta incidencias desde el móvil |
| **Familia / cliente** | Ve en el mapa dónde está el vehículo y recibe avisos |

Cada empresa ve **solo sus datos** (multi-tenant con aislamiento por `TenantId` en todas las consultas).

## Hoja de ruta

| Fase | Contenido | Estado |
|---|---|---|
| Día 1 | Estructura modular, Aspire (PostgreSQL + Redis), `/health`, CI, reglas de arquitectura con tests | ✅ |
| Fase 1 | **Tenants**: empresas, usuarios, JWT con roles · **Fleet**: CRUD de vehículos y conductores por empresa | 🔨 |
| Fase 2 | **Routes**: rutas, paradas, pasajeros, viajes, incidencias con estados · mapa en tiempo real (SignalR + GPS simulado) | ⏳ |
| Fase 3 | **Billing**: facturas mensuales automáticas (Hangfire, PDF, correo) · **Notifications** por eventos | 🔨 MVP de facturación hecho ([spec 004](docs/specs/004-billing-facturacion-mensual.md)) |

## Arquitectura

**Monolito modular** con Clean Architecture: un único despliegue, pero con módulos tan separados como si fueran microservicios.
Es la opción adecuada para un equipo pequeño: sin la complejidad operativa de los microservicios, y con la puerta abierta a extraer un módulo si algún día hace falta.

```mermaid
flowchart LR
    subgraph Host["FleetFlow.Api (host)"]
        direction LR
        T[Tenants] --- TC([Tenants.Contracts])
        F[Fleet] --- FC([Fleet.Contracts])
        R[Routes] --- RC([Routes.Contracts])
        B[Billing] --- BC([Billing.Contracts])
        N[Notifications] --- NC([Notifications.Contracts])
        F -.usa.-> TC
        R -.usa.-> FC
        B -.usa.-> RC
        N -.eventos.-> RC
    end
    Host --> PG[(PostgreSQL\nun esquema por módulo)]
    Host --> RD[(Redis)]
    Web[Angular + Leaflet] -->|REST + SignalR| Host
```

- Cada módulo tiene un proyecto de **implementación** (privado) y uno de **Contracts** (su API pública: DTOs, eventos, interfaces).
- **Regla de oro**: un módulo solo puede usar los `.Contracts` de otro. No es una convención de palabra: la comprueban
  [tests de arquitectura con NetArchTest](tests/FleetFlow.ArchitectureTests/ModuleBoundaryTests.cs) en cada build y en el CI.
- Cada módulo tiene su propio esquema de PostgreSQL y su `DbContext`. Los efectos entre módulos (p. ej. "viaje completado → facturar") van por **eventos de integración con Outbox**, para no perder mensajes si algo falla.

```
src/
  FleetFlow.AppHost/          Orquestación .NET Aspire (PostgreSQL, Redis, API, dashboard)
  FleetFlow.ServiceDefaults/  OpenTelemetry, health checks, resiliencia
  FleetFlow.Api/              Host que compone los módulos
  BuildingBlocks/             SharedKernel
  Modules/                    Tenants · Fleet · Routes · Billing · Notifications (+ .Contracts)
tests/                        Arquitectura · Integración (Testcontainers) · Unitarios
docs/specs/                   Specs con criterios de aceptación
```

## Cómo ejecutarlo

Requisitos: [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0) y Docker Desktop.

**Con .NET Aspire** (recomendado: incluye dashboard con logs, trazas y métricas):

```powershell
dotnet run --project src/FleetFlow.AppHost
```

Abre la URL del dashboard que aparece en consola. Aspire levanta PostgreSQL (con pgAdmin), Redis, Mailpit (correo de pruebas) y la API.

**Solo con Docker:**

```powershell
docker compose up --build
```

API en http://localhost:8080 · salud en http://localhost:8080/health · correos enviados en Mailpit, http://localhost:8025

**Facturación (spec 004):** en Development, el panel de Hangfire está en `/hangfire` (job `billing:monthly-invoices`, día 1 a las 06:00).
Para probarla a mano: `PUT /api/billing/profile` (datos fiscales, Admin), `POST /api/billing/customers` (cliente con tarifas),
y en la pantalla **Facturas** el botón *Facturar &lt;mes anterior&gt;*. El correo con el PDF aparece en Mailpit a los pocos segundos.

**Frontend (Angular):**

```powershell
cd frontend
npm ci
npm start        # http://localhost:4200 · /api se redirige a la API en http://localhost:8080
```

**Tests:**

```powershell
dotnet test FleetFlow.slnx            # arquitectura + integración (Testcontainers: necesita Docker en marcha)
cd frontend; npm test -- --watch=false
```

## Decisiones técnicas

| Decisión | Por qué |
|---|---|
| **.NET 10 LTS + Minimal APIs** | Soporte a largo plazo y endpoints ligeros, agrupados por módulo. |
| **Monolito modular** en vez de microservicios | Un equipo pequeño entrega más rápido con un solo despliegue; los límites entre módulos se garantizan con tests. |
| **Sin MediatR, AutoMapper ni MassTransit** | Pasaron a licencia comercial en 2025. Handlers propios, mapeo explícito y Outbox propio: menos magia y cero coste de licencias para el cliente. |
| **PostgreSQL con un esquema por módulo** | Aislamiento lógico entre módulos sin el coste de varias bases de datos. |
| **Multi-tenant por columna `TenantId` + query filters de EF Core** | Una sola base de datos para todas las empresas, con filtrado automático; el tenant sale del JWT, nunca del cliente. |
| **Outbox** para eventos entre módulos | Consistencia entre la escritura en BD y el evento, sin depender de un broker externo. |
| **Hangfire** | Facturación mensual programada y reintentos, con panel de control. Almacenamiento en el mismo PostgreSQL (esquema `hangfire`). Licencia LGPL: uso gratuito como librería. |
| **QuestPDF** (licencia Community) | PDF de facturas con una API fluida en C#, sin plantillas HTML ni navegador headless. Gratuita para proyectos open source y empresas con menos de 1 M$ de facturación anual. |
| **Correo por Outbox + SMTP** | La factura y su evento `InvoiceIssued` se guardan en la misma transacción; Notifications envía el correo después, con reintentos. Si el SMTP falla, la factura no se pierde. |
| **SignalR** | Posición de los vehículos en tiempo real en el mapa. |
| **.NET Aspire** | Un comando levanta toda la infraestructura local con observabilidad (OpenTelemetry) incluida. |
| **Testcontainers** | Los tests de integración usan un PostgreSQL real, no una base en memoria que se comporta distinto. |
| **Gestión central de paquetes** (`Directory.Packages.props`) | Una sola versión de cada dependencia en toda la solución. |

## Cómo se construyó

FleetFlow se desarrolla con **IA como herramienta de ingeniería, no como funcionalidad del producto**:

1. **Spec primero** (Spec-Driven Development): cada funcionalidad empieza con una spec en [`docs/specs/`](docs/specs/) con criterios de aceptación *Dado / Cuando / Entonces*.
2. **Tests en rojo** (TDD): un test por criterio, que falla antes de escribir la implementación. Se puede ver en el historial: por ejemplo, el commit `(ROJO)` de la spec 000 introduce una violación de arquitectura que los tests detectan, y el siguiente la corrige.
3. **Implementación con Claude Code**, guiada por [`CLAUDE.md`](CLAUDE.md), que fija el stack, las reglas de arquitectura y el flujo de trabajo.
4. **Revisión humana**: cada cambio lo reviso y decido yo antes de fusionarlo; el CI (build, tests y imagen Docker) tiene que estar en verde.

El objetivo es entregar rápido sin renunciar a la calidad: la IA acelera la escritura, y las specs, los tests y la revisión garantizan que lo escrito es lo que se pidió.

---

Desarrollado por **Juanfran** · [GitHub](https://github.com/Juanfranciscomp30)
