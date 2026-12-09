# Specs de FleetFlow

Cada funcionalidad empieza aquí, con criterios de aceptación Dado/Cuando/Entonces, antes de escribir tests o código.
Copia `_plantilla.md` como `NNN-nombre.md`.

| Nº | Spec | Módulo | Estado |
|---|---|---|---|
| 000 | [Reglas de dependencia del monolito modular](000-arquitectura-modular.md) | Todos | Implementada |
| 01 | [Tenants: empresas, usuarios y JWT](01-tenants.md) | Tenants | Implementada |
| 002 | [CRUD de vehículos por empresa](002-fleet-vehiculos.md) | Fleet | Implementada |
| 003 | [Rutas con paradas y asignación de vehículo y conductor](003-routes-rutas-paradas.md) | Routes | Implementada |
| 004 | [Facturación mensual con PDF y envío por correo](004-billing-facturacion-mensual.md) | Billing, Notifications | Implementada |
| 005 | [Incidencias con estados](005-incidencias.md) | Incidents | Implementada |
| 006 | [Pasajeros por parada, viajes y subida/bajada](006-routes-pasajeros-viajes.md) | Routes | Implementada |
| 007 | [GPS simulado y mapa de viajes en tiempo real](007-routes-mapa-tiempo-real.md) | Routes | Implementada |
| 010 | [Despliegue gratuito en Render](010-despliegue-render.md) | Host | Implementada |
| 011 | [Datos de ejemplo para la demo](011-datos-demo.md) | Herramienta | Implementada |
| 012 | [Login, registro y sesión en Angular](012-frontend-sesion.md) | Frontend | Implementada |
| 013 | [Autenticación de los módulos a través de Tenants](013-modulos-auth-tenants.md) | Fleet, Routes, Incidents, Billing | Implementada |
| 014 | [Sistema de diseño e interfaz](014-diseno-interfaz.md) | Frontend | Implementada |
| 015 | [Pantalla del conductor: mi ruta, viaje y subidas/bajadas](015-routes-pantalla-conductor.md) | Routes, Frontend | Implementada |
| 016 | [Pantalla de Rutas para la oficina: paradas en el mapa, asignación y pasajeros](016-routes-pantalla-rutas.md) | Routes, Frontend | Implementada |
| 017 | [Panel de inicio y avisos](017-panel-inicio.md) | Frontend | Implementada |
| 018 | [Clientes, tarifas y datos fiscales en la web](018-clientes-datos-fiscales.md) | Frontend | Implementada |
| 019 | [Página de inicio tras el login](019-inicio-tras-login.md) | Frontend | Implementada |
| 020 | [App móvil instalable (PWA) y GPS del móvil](020-pwa-app-movil.md) | Frontend, Routes | Implementada |
| 021 | [Enlace de seguimiento para familias](021-routes-seguimiento-familias.md) | Routes, Notifications | Implementada |
| 022 | [Caducidades de vehículos y conductores](022-fleet-caducidades.md) | Fleet, Notifications | Implementada |
| 023 | [Revisión de salida del conductor](023-routes-revision-salida.md) | Routes, Incidents | Implementada |
| 024 | [Presupuestos de servicios discrecionales](024-billing-presupuestos.md) | Billing | Implementada |
| 025 | [Aviso de retraso a las familias de la ruta](025-routes-avisos-retraso-familias.md) | Routes, Incidents, Notifications | Implementada |
| 026 | [Pasajeros con movilidad reducida y vehículos adaptados](026-accesibilidad-pasajeros-vehiculos.md) | Fleet, Routes | Implementada |
| 027 | [Mapa de la ruta en la pantalla del conductor](027-routes-mapa-conductor.md) | Routes, Frontend | Implementada |
| 028 | [Decisiones de Juanfran sobre las suposiciones de 004 y 021-026](028-decisiones-suposiciones.md) | Fleet, Routes, Frontend | Implementada |
