# Spec NNN · Título de la funcionalidad

- **Estado:** Borrador | Aprobada | Implementada
- **Módulo:** Tenants | Fleet | Routes | Billing | Notifications
- **Rama:** feature/modulo-tema
- **Tests:** ruta de los tests que la cubren

## Contexto

Qué problema resuelve, para qué rol (admin, oficina, conductor, familia/cliente) y por qué ahora.

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/modulo/... | oficina | ... |

Entidades, campos y reglas de validación relevantes.

## Criterios de aceptación

**CA-1. Nombre corto**
- Dado ...
- Cuando ...
- Entonces ...

**CA-2. Aislamiento multiempresa**
- Dado un usuario de la empresa A
- Cuando consulta o modifica datos de la empresa B
- Entonces recibe 404 y no ve ni altera nada

## Fuera de alcance

Lo que explícitamente no se hace en esta spec.
