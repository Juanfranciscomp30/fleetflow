# Spec 019 · Página de inicio tras el login

- **Estado:** Implementada
- **Módulo:** Frontend
- **Rama:** feature/frontend-inicio-tras-login
- **Tests:** `frontend/src/app/core/session.spec.ts`, `auth.guard.spec.ts`, `auth.service.spec.ts`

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

## Tests de otras specs que cambian

Solo cambia la página esperada, no lo que se comprueba. Van en un commit aparte:

- Spec 012: `session.spec.ts` (página de cada rol), `auth.guard.spec.ts` (CA12 y CA16: Driver fuera de su sitio, `/login`, `/registro` y la raíz con sesión) y `auth.service.spec.ts` (`homeUrl()` tras login, al recuperar sesión y tras registrarse).
- Spec 015: `auth.guard.spec.ts`, CA7 (Office que abre `/conductor` acaba en `/inicio`).
- Spec 016: `auth.guard.spec.ts`, CA7 (Driver que abre `/rutas` acaba en `/conductor`).
