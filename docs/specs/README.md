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
| 004 | [Pasajeros por parada, viajes y subida/bajada](004-routes-pasajeros-viajes.md) | Routes | Implementada |
| 005 | [Incidencias con estados](005-incidencias.md) | Incidents | Implementada |
| 006 | [Pasajeros por parada, viajes y subida/bajada](006-routes-pasajeros-viajes.md) | Routes | Implementada |
| 007 | [GPS simulado y mapa de viajes en tiempo real](007-routes-mapa-tiempo-real.md) | Routes | En curso (API hecha) |
| 010 | [Despliegue gratuito en Render](010-despliegue-render.md) | Host | Implementada |
| 011 | [Datos de ejemplo para la demo](011-datos-demo.md) | Herramienta | Implementada |
| 012 | [Login, registro y sesión en Angular](012-frontend-sesion.md) | Frontend | Implementada |
| 013 | [Autenticación de los módulos a través de Tenants](013-modulos-auth-tenants.md) | Fleet, Routes, Incidents, Billing | Implementada |
