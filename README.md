# FleetFlow

[![CI](https://github.com/Juanfranciscomp30/fleetflow/actions/workflows/ci.yml/badge.svg)](https://github.com/Juanfranciscomp30/fleetflow/actions/workflows/ci.yml)
![.NET 10](https://img.shields.io/badge/.NET-10-512BD4)
![Angular](https://img.shields.io/badge/Angular-22-DD0031)
![Tests](https://img.shields.io/badge/tests-764%20en%20verde-2ea44f)

**Plataforma SaaS multiempresa para pymes de transporte**: rutas, flota, pasajeros, incidencias, presupuestos y facturación en un solo sitio, con app móvil para el conductor y un enlace de seguimiento para las familias.

<p align="center">
  <img src="docs/readme/inicio.jpg" alt="Panel de inicio de FleetFlow" width="100%">
</p>

## 🚀 Pruébalo ahora

| | |
|---|---|
| **Demo en vivo** | **https://fleetflow-9g5s.onrender.com** |
| **Usuario** | `admin@autocaresdemo.es` |
| **Contraseña** | `Demo2026!` |

> ⏳ **La primera carga puede tardar alrededor de 1 minuto.** La demo está en el plan gratuito de Render, que duerme el servidor tras un rato sin visitas. Después va con normalidad.

La empresa de ejemplo, *Autocares Demo S.L.* (Valencia), ya trae datos: 4 autocares, 2 rutas con paradas, 13 pasajeros, un viaje escolar en curso, incidencias, clientes con tarifa y facturas, documentos con caducidad, 3 presupuestos, un autocar adaptado con un alumno en silla de ruedas y el enlace de seguimiento de una familia. Hay tres usuarios, uno por rol, todos con la misma contraseña:

| Usuario | Rol | Qué ver |
|---|---|---|
| `admin@autocaresdemo.es` | Administración | Todo: panel, flota, rutas, mapa en vivo, incidencias, facturas, clientes y datos fiscales |
| `oficina@autocaresdemo.es` | Oficina | El día a día: rutas, pasajeros, mapa e incidencias |
| `conductor@autocaresdemo.es` | Conductor | **Mi ruta** en el móvil: iniciar el viaje, marcar quién sube y baja, compartir el GPS |

**Recorrido sugerido (5 minutos):** entra como administración y mira el panel de inicio → abre **Mapa en vivo** y verás el autocar moverse por Valencia → en otra pestaña (o en el móvil) entra como conductor, marca que sube un alumno y vuelve al mapa: el número de pasajeros a bordo cambia al momento → reporta una incidencia y síguela hasta *Resuelta* → en **Facturas**, descarga el PDF de una factura.

## 📱 La app móvil

FleetFlow es una **PWA**: la misma web se instala en el móvil como una app, con su icono, a pantalla completa y sin pasar por ninguna tienda ([spec 020](docs/specs/020-pwa-app-movil.md)).

**Cómo instalarla**

- **Android (Chrome):** abre la demo, entra y en el menú de usuario pulsa **Instalar app** (o en el menú ⋮ de Chrome, *Instalar aplicación*).
- **iPhone (Safari):** abre la demo en Safari, pulsa **Compartir** (el cuadrado con la flecha hacia arriba) y luego **Añadir a pantalla de inicio**. En el menú de usuario, *Instalar app* recuerda estos pasos.

**Qué aporta al conductor**

- **Mi ruta** pensada para el móvil: paradas en orden, pasajeros por parada y botones grandes de *Sube* / *Baja*.
- **GPS real del móvil**: con *Compartir mi ubicación*, la posición del teléfono sustituye a la simulada y la oficina ve el autocar en el mapa en tiempo real (SignalR).
- **Funciona sin cobertura**: la app arranca sin conexión y muestra la última ruta descargada. Solo se guarda en el móvil lo que necesita el conductor, y se borra al cerrar sesión.
- **Avisa de versiones nuevas** con un botón *Actualizar*.

<p align="center">
  <img src="docs/readme/conductor-movil.jpg" alt="Mi ruta del conductor en el móvil" width="250">
  &nbsp;&nbsp;
  <img src="docs/readme/inicio-movil.jpg" alt="Panel de inicio en el móvil" width="250">
  &nbsp;&nbsp;
  <img src="docs/readme/login-movil.jpg" alt="Acceso desde el móvil" width="250">
</p>

## 🆕 Novedades de diciembre

Seis mejoras salidas del estudio de mercado del 04/12/2026, cada una con su spec y sus tests ([specs 021 a 026](docs/specs/README.md)):

| Mejora | Qué hace | Cómo probarla en la demo |
|---|---|---|
| **Seguimiento para familias** ([021](docs/specs/021-routes-seguimiento-familias.md)) | Cada pasajero tiene un enlace privado, sin app ni contraseña, donde la familia ve si ha subido o bajado y dónde está el autocar; si quiere, también le llega un correo | En **Rutas**, abre una ruta y pulsa *Enlace para la familia* en un pasajero |
| **Caducidades** ([022](docs/specs/022-fleet-caducidades.md)) | ITV, seguro, tacógrafo, carnet D, CAP… con semáforo (*Al día*, *Caduca en N días*, *Caducado*), aviso en el panel de inicio y recordatorio por correo | En **Flota**, pulsa *Documentos* en un vehículo |
| **Revisión de salida** ([023](docs/specs/023-routes-revision-salida.md)) | Antes de salir, el conductor repasa 8 puntos (luces, frenos, extintor…) en el móvil; si algo falla se abre sola una incidencia de avería | Entra como conductor y pulsa *Iniciar viaje* |
| **Presupuestos** ([024](docs/specs/024-billing-presupuestos.md)) | Excursiones, bodas y traslados: presupuesto con PDF, envío por correo, aceptado o rechazado y paso a factura con un clic | En **Facturas → Presupuestos** |
| **Aviso de retraso** ([025](docs/specs/025-routes-avisos-retraso-familias.md)) | Ante un retraso o una avería en una ruta, la oficina avisa a todas las familias de esa ruta a la vez, por correo y en su enlace de seguimiento | En **Incidencias**, abre un retraso con ruta y pulsa *Avisar a las familias* |
| **Accesibilidad** ([026](docs/specs/026-accesibilidad-pasajeros-vehiculos.md)) | Plazas para silla de ruedas en cada vehículo y pasajeros que las necesitan; FleetFlow impide asignar a una ruta un autocar que no sirve | En **Flota**, columna *Accesible*; en una ruta, *Necesita plaza de silla de ruedas* |

<p align="center">
  <img src="docs/readme/seguimiento-familias-movil.jpg" alt="Enlace de seguimiento de la familia con un aviso de retraso" width="250">
  &nbsp;&nbsp;
  <img src="docs/readme/revision-salida-movil.jpg" alt="Revisión de salida del conductor en el móvil" width="250">
</p>

| Caducidades con semáforo y vehículos adaptados | Presupuestos |
|---|---|
| ![Documentos de un vehículo con su caducidad](docs/readme/caducidades.jpg) | ![Listado de presupuestos](docs/readme/presupuestos.jpg) |

<p align="center">
  <img src="docs/readme/aviso-retraso.jpg" alt="Aviso de retraso a las familias desde una incidencia" width="80%">
</p>

## Qué problema resuelve

Una empresa de transporte escolar o de trabajadores suele llevar las rutas en Excel, las incidencias por WhatsApp y las facturas a mano. FleetFlow lo centraliza:

| Rol | Qué hace en FleetFlow |
|---|---|
| **Administración** | Da de alta la empresa, los usuarios, los vehículos y sus documentos, los clientes y los datos fiscales; hace presupuestos |
| **Oficina** | Diseña rutas y paradas, asigna autocar, conductor y pasajeros, sigue el mapa en vivo y las incidencias, y avisa a las familias de los retrasos |
| **Conductor** | Desde el móvil hace la revisión de salida, inicia el viaje, marca quién sube y baja en cada parada y reporta incidencias |
| **Familia** | Sin cuenta ni app: abre su enlace privado y ve si su hijo ha subido, dónde está el autocar y los avisos de retraso |

Cada empresa ve **solo sus datos**: el aislamiento por `TenantId` se aplica en todas las consultas, y la empresa sale del token, nunca de lo que envía el navegador.

## Capturas

| Mapa en vivo (SignalR) | Flota |
|---|---|
| ![Mapa en vivo](docs/readme/mapa.jpg) | ![Flota](docs/readme/flota.jpg) |
| **Incidencias con estados** | **Facturas (modo oscuro)** |
| ![Incidencias](docs/readme/incidencias.jpg) | ![Facturas en modo oscuro](docs/readme/facturas-oscuro.jpg) |

La interfaz tiene modo claro y oscuro, y se adapta a móvil, tablet y escritorio ([spec 014](docs/specs/014-diseno-interfaz.md)).

## Funcionalidades

| Módulo | Qué incluye |
|---|---|
| **Tenants** | Registro de empresas, usuarios con roles (Administración, Oficina, Conductor), login con JWT |
| **Fleet** | Alta, edición y baja de vehículos por empresa (matrícula, marca, modelo, plazas y plazas para silla de ruedas); documentos con caducidad (ITV, seguro, tacógrafo, carnet D, CAP…) y semáforo |
| **Routes** | Rutas con paradas en el mapa, asignación de autocar, conductor y pasajeros; viajes con revisión de salida y subidas y bajadas; mapa en tiempo real con GPS simulado o del móvil; enlace de seguimiento y avisos de retraso para las familias; pasajeros con movilidad reducida |
| **Incidents** | Incidencias con flujo de estados *Abierta → En curso → Resuelta* e historial; las averías de la revisión de salida se abren solas |
| **Billing** | Clientes con tarifas, datos fiscales y **facturación mensual automática**: Hangfire genera las facturas el día 1, con su PDF; **presupuestos** con PDF que pasan a factura |
| **Notifications** | Correos desencadenados por eventos con Outbox: facturas, presupuestos, caducidades próximas y avisos a las familias (subidas y bajadas, retrasos) |

## Arquitectura

**Monolito modular** con Clean Architecture: un único despliegue, pero con módulos tan separados como si fueran microservicios. Es la opción adecuada para un equipo pequeño: sin la complejidad operativa de los microservicios, y con la puerta abierta a extraer un módulo si algún día hace falta.

```mermaid
flowchart LR
    subgraph Host["FleetFlow.Api (host)"]
        direction LR
        T[Tenants] --- TC([Tenants.Contracts])
        F[Fleet] --- FC([Fleet.Contracts])
        R[Routes] --- RC([Routes.Contracts])
        I[Incidents] --- IC([Incidents.Contracts])
        B[Billing] --- BC([Billing.Contracts])
        N[Notifications] --- NC([Notifications.Contracts])
        F -.usa.-> TC
        R -.usa.-> TC
        I -.usa.-> TC
        I -.usa.-> FC
        B -.usa.-> TC
        N -.eventos con Outbox.-> BC
    end
    Host --> PG[(PostgreSQL<br/>un esquema por módulo)]
    Host --> RD[(Redis)]
    Web[Angular PWA + Leaflet] -->|REST + SignalR| Host
```

- Cada módulo tiene un proyecto de **implementación** (privado) y uno de **Contracts** (su API pública: DTOs, eventos, interfaces).
- **Regla de oro**: un módulo solo puede usar los `.Contracts` de otro. No es una convención de palabra: la comprueban
  [tests de arquitectura con NetArchTest](tests/FleetFlow.ArchitectureTests/ModuleBoundaryTests.cs) en cada build y en el CI.
- Cada módulo tiene su propio esquema de PostgreSQL y su `DbContext`. Los efectos entre módulos (por ejemplo, "factura emitida → enviar correo") van por **eventos de integración con Outbox**, para no perder mensajes si algo falla.

**Stack:** .NET 10 (LTS) · ASP.NET Core Minimal APIs · EF Core + PostgreSQL · Redis · SignalR · Hangfire · QuestPDF · ASP.NET Identity + JWT · .NET Aspire + OpenTelemetry · Angular 22 + Leaflet + Service Worker · xUnit + Testcontainers + NetArchTest · Vitest · Docker · GitHub Actions · Render.

```
src/
  FleetFlow.AppHost/          Orquestación .NET Aspire (PostgreSQL, Redis, Mailpit, API, dashboard)
  FleetFlow.ServiceDefaults/  OpenTelemetry, health checks, resiliencia
  FleetFlow.Api/              Host que compone los módulos y sirve el frontend
  BuildingBlocks/             SharedKernel (incluye la mensajería de integración)
  Modules/                    Tenants · Fleet · Routes · Incidents · Billing · Notifications (+ .Contracts)
frontend/                     Angular (PWA)
tests/                        Arquitectura · API · Integración (Testcontainers) · Unitarios por módulo
tools/FleetFlow.DemoSeed/     Carga los datos de la demo usando solo la API pública
docs/specs/                   Specs con criterios de aceptación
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
| **Hangfire** | Facturación mensual programada y reintentos, con panel de control. Guarda sus datos en el mismo PostgreSQL (esquema `hangfire`). Licencia LGPL: uso gratuito como librería. |
| **QuestPDF** (licencia Community) | PDF de facturas con una API fluida en C#, sin plantillas HTML ni navegador headless. |
| **SignalR** | Posición de los vehículos en tiempo real en el mapa, venga del simulador o del GPS del móvil. |
| **PWA** en vez de app nativa | La misma base de código y el mismo despliegue sirven para escritorio y móvil, sin tiendas ni firmas. Para el conductor basta: GPS, pantalla completa y arranque sin conexión. |
| **.NET Aspire** | Un comando levanta toda la infraestructura local con observabilidad (OpenTelemetry) incluida. |
| **Testcontainers** | Los tests de integración usan un PostgreSQL real, no una base en memoria que se comporta distinto. |
| **Render (plan gratuito)** | Despliegue reproducible desde [`render.yaml`](render.yaml): una imagen Docker con la API y el Angular, PostgreSQL y Redis gestionados. |

## Calidad y tests

**764 tests en verde**: 420 de backend y 344 de frontend. El CI de GitHub Actions los pasa en cada PR, y `main` está protegida: solo entra código por PR con el CI en verde.

| Tipo | Herramienta | Qué comprueba |
|---|---|---|
| Arquitectura | NetArchTest | Que ningún módulo use el interior de otro, y otras reglas de dependencia |
| Integración | xUnit + Testcontainers (PostgreSQL real) | Cada endpoint contra la base de datos real, incluido el aislamiento entre empresas |
| Unitarios | xUnit | Reglas de dominio: estados de incidencias, cálculo de facturas, simulador GPS… |
| Frontend | Vitest | Pantallas, servicios, guardas de rol y la PWA |
| Imagen | Docker | Que la imagen de producción se construye |

Cada test está ligado a un criterio de aceptación de su spec (`CA-1`, `CA-2`…), así que se puede seguir de la spec al test y del test al código.

## Cómo se construyó

FleetFlow se desarrolla con **IA como herramienta de ingeniería, no como funcionalidad del producto**:

1. **Spec primero** (Spec-Driven Development): cada funcionalidad empieza con una spec en [`docs/specs/`](docs/specs/) con criterios de aceptación *Dado / Cuando / Entonces*. Hay [26 specs](docs/specs/README.md), todas implementadas.
2. **Tests en rojo** (TDD): un test por criterio, que falla antes de escribir la implementación. Se ve en el historial: por ejemplo, el commit `(ROJO)` de la spec 000 introduce una violación de arquitectura que los tests detectan, y el siguiente la corrige.
3. **Implementación con Claude Code**, guiada por [`CLAUDE.md`](CLAUDE.md), que fija el stack, las reglas de arquitectura y el flujo de trabajo.
4. **Revisión y CI**: cada PR se revisa contra su spec y solo se fusiona con el CI en verde (build, 764 tests e imagen Docker). Las decisiones de producto y de arquitectura las tomo yo.

El objetivo es entregar rápido sin renunciar a la calidad: la IA acelera la escritura, y las specs, los tests y la revisión garantizan que lo escrito es lo que se pidió.

## Cómo ejecutarlo en local

Requisitos: [SDK de .NET 10](https://dotnet.microsoft.com/download/dotnet/10.0), [Node.js 22](https://nodejs.org/) y Docker Desktop.

**1. Levantar el backend**

Con **.NET Aspire** (recomendado: incluye un dashboard con logs, trazas y métricas):

```powershell
dotnet run --project src/FleetFlow.AppHost
```

Abre la URL del dashboard que aparece en la consola. Aspire levanta PostgreSQL (con pgAdmin), Redis, Mailpit (correo de pruebas) y la API.

O **solo con Docker** (API y web en la misma imagen, como en Render):

```powershell
docker compose up --build
```

Web y API en http://localhost:8080 · salud en http://localhost:8080/health · correos enviados en Mailpit, http://localhost:8025

**2. Cargar los datos de la demo** (la misma empresa, usuarios, rutas y facturas que la demo en vivo):

```powershell
dotnet run --project tools/FleetFlow.DemoSeed -- http://localhost:8080
```

Se puede lanzar varias veces sin duplicar datos. Contra la demo de Render, se cambia la URL por la pública.

**3. Frontend en modo desarrollo** (opcional, con recarga en caliente):

```powershell
cd frontend
npm ci
npm start        # http://localhost:4200 · /api se redirige a la API en http://localhost:8080
```

**Facturación:** en Development, el panel de Hangfire está en `/hangfire` (job `billing:monthly-invoices`, día 1 a las 06:00). En la pantalla **Facturas**, el botón *Facturar &lt;mes anterior&gt;* lo lanza a mano; el correo con el PDF aparece en Mailpit a los pocos segundos.

**Tests:**

```powershell
dotnet test FleetFlow.slnx                 # backend: arquitectura, unitarios e integración (necesita Docker en marcha)
cd frontend; npm test -- --watch=false     # frontend (Vitest)
```

---

Desarrollado por **Juanfran** · [GitHub](https://github.com/Juanfranciscomp30)
