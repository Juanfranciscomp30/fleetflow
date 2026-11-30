# Spec 012 · Login, registro y sesión en Angular

- **Estado:** Implementada
- **Módulo:** Frontend (Angular), sobre los endpoints de Tenants (spec 01)
- **Rama:** feature/frontend-sesion
- **Tests:** `frontend/src/app/core/*.spec.ts`, `frontend/src/app/auth/**/*.spec.ts`, `frontend/src/app/app.spec.ts`

## Contexto

Hoy, al abrir Flota sin sesión, la pantalla dice "Inicia sesión para ver la flota" pero no hay ninguna pantalla de login.
El frontend lee un token provisional de `localStorage` (`fleetflow.token`) que hay que pegar a mano y que caduca a los 60 minutos sin avisar.

Tenants ya emite el JWT (`POST /api/auth/login`), da de alta empresas (`POST /api/tenants`) y devuelve el perfil (`GET /api/me`).
Esta spec conecta el frontend a todo eso para que Admin, Office y Driver puedan entrar, trabajar y salir sin tocar el navegador.

## Decisiones técnicas

| Tema | Decisión | Motivo |
|---|---|---|
| Estado de sesión | `AuthService` con signals; la sesión (`accessToken`, `expiresAt`, perfil de `/api/me`) se guarda en `localStorage` con la clave `fleetflow.session` | Sobrevive a recargar la página; sin librerías externas |
| Rol y nombre | Se leen de `GET /api/me` justo después del login, no decodificando el JWT | Una sola fuente y sin depender del nombre del claim |
| Caducidad | Al arrancar se descarta una sesión con `expiresAt` pasado; con la sesión abierta, un temporizador cierra la sesión al llegar `expiresAt` | Sin refresh token en el MVP (spec 01) |
| Protección de rutas | `authGuard` funcional: sin sesión redirige a `/login?returnUrl=<url>`; con sesión pero sin rol permitido redirige a la página de inicio de su rol | Evita pantallas que solo muestran errores |
| Interceptor | Añade `Authorization: Bearer` a `/api/*` salvo login y registro; ante un `401` cierra la sesión y lleva a `/login?returnUrl=<url actual>&expired=1` | Un token caducado o revocado no deja la app en un estado raro |
| `returnUrl` | Solo se acepta una ruta interna (empieza por `/` y no por `//`) | Evita redirecciones abiertas |
| Menú por rol | Admin y Office: Flota, Incidencias, Facturas. Driver: Incidencias | Coincide con las políticas del backend (Fleet y Billing: Admin/Office; Incidents: los tres) |
| Página de inicio | Admin y Office → `/flota`; Driver → `/incidencias` | La primera pantalla que pueden usar |
| Registro | Pantalla pública `/registro` que crea empresa + admin y entra directamente | El registro de empresas es público (spec 01) y así la demo arranca desde cero |
| Roles en pantalla | Admin → "Administración", Office → "Oficina", Driver → "Conductor" | Roles en inglés en el código, en español en la interfaz |

## Pantallas y rutas

| Ruta | Acceso | Descripción |
|---|---|---|
| `/login` | Pública | Email y contraseña. Enlace a `/registro` |
| `/registro` | Pública | Nombre de empresa, CIF, nombre, email y contraseña del administrador |
| `/flota`, `/facturas` | Admin, Office | Pantallas existentes |
| `/incidencias` | Admin, Office, Driver | Pantalla existente |
| `/` | Con sesión | Redirige a la página de inicio del rol |

## Criterios de aceptación

**CA-1. Ruta protegida sin sesión**
- Dado que no hay sesión
- Cuando abro `/flota`
- Entonces se me lleva a `/login?returnUrl=%2Fflota`

**CA-2. Login correcto**
- Dado un usuario registrado en `/login`
- Cuando envío email y contraseña correctos
- Entonces se guarda la sesión con el token, su caducidad y el perfil de `/api/me`, y se me lleva al `returnUrl` (o a la página de inicio de mi rol si no hay)

**CA-3. Credenciales erróneas**
- Dado que estoy en `/login`
- Cuando la API responde `401`
- Entonces veo "Email o contraseña incorrectos." y sigo en `/login` sin sesión

**CA-4. Formulario de login no válido**
- Dado el formulario vacío o con un email mal formado
- Cuando pulso "Entrar"
- Entonces no se llama a la API

**CA-5. returnUrl externo**
- Dado `returnUrl=//evil.example` o `returnUrl=https://evil.example`
- Cuando hago login
- Entonces se me lleva a la página de inicio de mi rol

**CA-6. Bearer en las llamadas a la API**
- Dada una sesión abierta
- Cuando la app llama a `/api/fleet/vehicles`
- Entonces la petición lleva `Authorization: Bearer <token>`; las llamadas a `/api/auth/login` y `POST /api/tenants` no lo llevan

**CA-7. 401 de la API**
- Dada una sesión abierta
- Cuando una llamada a la API responde `401`
- Entonces se borra la sesión y se me lleva a `/login?returnUrl=<url actual>&expired=1`, donde veo "Tu sesión ha caducado. Vuelve a iniciar sesión."

**CA-8. Sesión caducada al arrancar**
- Dada una sesión guardada con `expiresAt` en el pasado
- Cuando abro la app
- Entonces no hay sesión y se borra de `localStorage`

**CA-9. Caducidad con la app abierta**
- Dada una sesión que caduca dentro de un rato
- Cuando llega `expiresAt`
- Entonces se cierra la sesión y se me lleva a `/login` con el aviso de sesión caducada

**CA-10. Cerrar sesión**
- Dada una sesión abierta
- Cuando pulso "Cerrar sesión"
- Entonces se borra la sesión y se me lleva a `/login`

**CA-11. Menú según rol**
- Dada una sesión de `Driver`
- Cuando veo la barra superior
- Entonces aparecen "Mi ruta" (desde la spec 015) e "Incidencias", junto a mi nombre, mi empresa y "Conductor"; con `Admin` u `Office` aparecen Flota, Rutas, Mapa en vivo, Incidencias y Facturas (Mapa en vivo desde la spec 007 y Rutas desde la 016)

**CA-12. Ruta no permitida para el rol**
- Dada una sesión de `Driver`
- Cuando abro `/flota`
- Entonces se me lleva a `/incidencias`

**CA-13. Sin menú sin sesión**
- Dado que no hay sesión
- Cuando estoy en `/login`
- Entonces la barra superior no muestra enlaces ni "Cerrar sesión"

**CA-14. Registro de empresa**
- Dado que estoy en `/registro`
- Cuando envío datos válidos y la API responde `201`
- Entonces se hace login con ese email y contraseña y entro en `/flota`

**CA-15. Registro con CIF o email repetido**
- Dado que la API responde `409`
- Cuando envío el registro
- Entonces veo el `detail` del `ProblemDetails` (o "Ese CIF o email ya está registrado.")

**CA-16. Ya con sesión en /login**
- Dada una sesión abierta
- Cuando abro `/login` o `/registro`
- Entonces se me lleva a la página de inicio de mi rol

## Fuera de alcance

- Refresh token, "recordarme" y recuperar contraseña.
- Gestión de usuarios desde la interfaz (`POST /api/users`): queda para otra spec.
- Rol `Family`.
- Quitar la autenticación provisional de los módulos Fleet, Incidents y Billing: va en una spec aparte (backend).
