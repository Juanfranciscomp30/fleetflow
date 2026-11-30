# Spec 019 · Página de inicio tras el login

- **Estado:** Implementada
- **Módulo:** Frontend
- **Rama:** feature/frontend-inicio-tras-login
- **Tests:** `frontend/src/app/core/session.spec.ts`

## Contexto

Con el panel de inicio (spec 017) y la pantalla Mi ruta del conductor (spec 015), cada rol tiene ya una pantalla pensada para
empezar el día. Hasta ahora, tras el login, la oficina entraba en Flota y el conductor en Incidencias (spec 012).

## Decisión

| Rol | Antes (spec 012) | Ahora |
|---|---|---|
| Admin, Office | `/flota` | `/inicio` (panel) |
| Driver | `/incidencias` | `/conductor` (Mi ruta) |

`homeFor()` es la única fuente: la usan el login, el registro, los guardas de ruta y la redirección por defecto.

## Criterios de aceptación

**CA-1. Página de inicio por rol**
- Dado un Admin u Office, cuando inicia sesión o entra en una ruta que no le corresponde, entonces va a `/inicio`
- Dado un Driver, entonces va a `/conductor`

Actualiza el test "Admin y Office empiezan en Flota; Driver en Incidencias" de la spec 012, en un commit aparte.
