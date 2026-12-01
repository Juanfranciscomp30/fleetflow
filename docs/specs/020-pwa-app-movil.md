# Spec 020 · App móvil instalable (PWA)

- **Estado:** Implementada (PR #25)
- **Módulo:** Frontend (+ Routes para el GPS del móvil y host para las cabeceras)
- **Rama:** feature/frontend-pwa
- **Tests:** `frontend/src/app/pwa/*.spec.ts` (CA-1, CA-2, CA-4 a CA-9), `frontend/src/app/routes/live-map/*.spec.ts` (CA-13), `frontend/src/app/routes/driver/*.spec.ts` (CA-7, CA-8, CA-11),
  `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/DevicePositionTests.cs` (CA-10, CA-12) y
  `tests/FleetFlow.Api.Tests/FrontendHostingTests.cs` (CA-3)

## Contexto

El conductor ya usa **Mi ruta** (spec 015) desde el móvil, pero tiene que abrir el navegador y escribir la dirección, y si
se queda sin cobertura en mitad de la ruta la pantalla se queda en blanco. Angel Arcos (ITEXON) pidió ver FleetFlow como
app móvil en la demo del 15/12.

En lugar de una app nativa (Ionic + Capacitor o .NET MAUI, con un segundo proyecto, tiendas y firmas), el Angular actual se
convierte en una **PWA**: se instala desde el navegador en Android e iOS, abre a pantalla completa con su icono, arranca sin
conexión y, en la pantalla del conductor, envía la **posición real del GPS del móvil** al Mapa en vivo (spec 007) en lugar de
la simulada. Es el mismo código y el mismo despliegue en Render (spec 010).

Roles: la instalación y el arranque sin conexión sirven para todos los roles; el modo sin conexión de datos y el GPS son
solo del **Driver**. Admin y Office siguen viendo el Mapa en vivo como hasta ahora.

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST | /api/routes/trips/{id}/position | Driver | Posición del móvil del conductor: `{ latitude, longitude, accuracyMeters, at }`. 204 |
| GET | /api/routes/trips/active | Admin, Office | (spec 007) la última posición indica también su origen |
| Hub SignalR | /hubs/tracking | Admin, Office | (spec 007) `PositionUpdated` llega igual venga del simulador o del móvil |

**Reglas de la posición del móvil**
- Solo el conductor asignado a la ruta del viaje y con el viaje **en curso**. Otro conductor, otra empresa o un viaje
  terminado: 404 (como en la spec 006). Admin y Office: 403.
- `latitude` entre -90 y 90, `longitude` entre -180 y 180, `accuracyMeters` ≥ 0. Si no: 400.
- Se descartan sin error (204) las posiciones con `accuracyMeters` > 100 (GPS poco fiable) y las que tienen `at` anterior
  a la última guardada **del móvil** (llegan desordenadas); frente a una posición simulada siempre gana el móvil. El
  servidor guarda `at` del cliente, pero si se aleja más de 1 minuto de su reloj (adelantado o atrasado) usa la hora del
  servidor.
- **Trip** gana `LastPositionSource` (`Simulated` | `Device`). **TripPositionDto** gana `Source` con el mismo valor.
- El **simulador** (spec 007) no mueve un viaje cuya última posición sea `Device` y tenga menos de
  `Routes:Simulation:DeviceTimeoutSeconds` (60 s por defecto). Si el móvil deja de enviar más tiempo, el simulador lo retoma
  desde donde calcule por tiempo, para que la demo no se quede con un autocar parado.

**PWA (frontend)**
- `@angular/service-worker` (`ng add @angular/pwa` como punto de partida). El service worker solo se registra en el build de
  producción (`registerWhenStable:30000`); en desarrollo y en los tests no.
- `public/manifest.webmanifest`: `name` "FleetFlow", `short_name` "FleetFlow", `lang` "es", `start_url` "/", `scope` "/",
  `display` "standalone", `orientation` "portrait", `theme_color` #0b2327 (la barra lateral, igual que el `theme-color`
  actual de `index.html`), `background_color` #0b2327.
- **Iconos** con la paleta de la spec 014: fondo petróleo #0F766E y una silueta de autobús en ámbar #F59E0B. Fuente en SVG
  (`public/icons/icon.svg`) y PNG en 192 y 512 px (`purpose: any`), 192 y 512 px maskable (dibujo dentro del 80 % central,
  `purpose: maskable`), `apple-touch-icon` de 180 px sin transparencia y el `favicon.ico` regenerado desde el mismo dibujo.
- `index.html` gana `<link rel="manifest">`, `<link rel="apple-touch-icon">`, `apple-mobile-web-app-capable`,
  `apple-mobile-web-app-status-bar-style` "default" (con "black-translucent" la app quedaría debajo de la barra de estado del iPhone) y `apple-mobile-web-app-title` "FleetFlow".
- `ngsw-config.json`:
  - `assetGroups`: `app` (index.html, js, css, manifest, favicon) con `installMode: prefetch`; `assets` (iconos, fuentes,
    imágenes) con `installMode: lazy`. Las teselas de OpenStreetMap **no** se cachean.
  - `dataGroups`: solo `driver` con `/api/routes/mine` y `/api/routes/*/trips/current`, estrategia `freshness`,
    `timeout` 5 s, `maxAge` 12 h, `maxSize` 20. **Ninguna otra URL de `/api` se cachea** (facturas, clientes, datos fiscales,
    usuarios). Las peticiones POST nunca se cachean.
- Nuevo `PwaService` (`frontend/src/app/pwa/`) con `online` (signal desde `navigator.onLine` y los eventos `online`/`offline`),
  `canInstall`, `isIos`, `isStandalone` y `install()`.

## Criterios de aceptación

### Instalación

**CA-1. Manifest e iconos válidos**
- Dado el build de producción
- Cuando se lee `manifest.webmanifest`
- Entonces tiene `name`, `short_name`, `start_url` "/", `display` "standalone", `theme_color`, `background_color` y al menos
  un icono de 192 px y otro de 512 px `any` y otro de 512 px `maskable`
- Y cada icono que declara existe en `public/` con el tamaño que dice
- Y `index.html` enlaza el manifest y el `apple-touch-icon`
- Y Lighthouse (o la pestaña Application de Chrome) marca la app como instalable sobre el despliegue de Render

**CA-2. Service worker solo en producción**
- Dado el build de producción, entonces genera `ngsw-worker.js` y `ngsw.json` y la app registra el service worker
- Dado el modo desarrollo o los tests, entonces no se registra

**CA-3. Cabeceras del servidor**
- Cuando el host (spec 010) sirve `manifest.webmanifest`, entonces el `Content-Type` es `application/manifest+json`
- Y `index.html`, `ngsw.json` y `ngsw-worker.js` llevan `Cache-Control: no-cache`, para que una versión nueva llegue en la
  siguiente visita y no quede un service worker viejo atascado
- Y una ruta `/api` inexistente sigue dando 404 y no `index.html` (spec 010)

**CA-4. Botón "Instalar app" en Android y escritorio**
- Dado un navegador que lanza `beforeinstallprompt` (Chrome, Edge) y la app no instalada
- Entonces el menú de usuario muestra "Instalar app"
- Cuando lo pulsa, entonces se abre el diálogo de instalación del navegador; si acepta, o si la app ya se abrió instalada
  (`display-mode: standalone`), el botón desaparece

**CA-5. Instrucciones en iPhone**
- Dado Safari en iOS (no lanza `beforeinstallprompt`) y la app no instalada
- Entonces el menú de usuario muestra "Instalar app" y, al pulsarlo, una ayuda corta: "Pulsa Compartir y luego
  Añadir a pantalla de inicio", con el icono de compartir
- Y abierta desde el icono de la pantalla de inicio, no se muestra

**CA-6. Versión nueva**
- Dado que hay una versión nueva desplegada y la app abierta
- Cuando el service worker la descarga (`VERSION_READY`)
- Entonces aparece un aviso (spec 017) "Hay una versión nueva de FleetFlow" con el botón "Actualizar", que recarga la página
- Y si el service worker queda en estado irrecuperable (`unrecoverable`), se recarga sin preguntar

### Sin conexión (conductor)

**CA-7. Arranca sin conexión**
- Dado un usuario que ya abrió la app una vez con conexión
- Cuando la abre sin conexión (modo avión)
- Entonces se carga la estructura de la app (no la página de error del navegador) y una franja fija dice
  "Sin conexión. Verás los últimos datos guardados."
- Y al volver la conexión, la franja desaparece sola

**CA-8. Mi ruta sin conexión**
- Dado un conductor que abrió Mi ruta con conexión (rutas y viaje en curso guardados)
- Cuando pierde la conexión y vuelve a abrir Mi ruta
- Entonces ve su ruta, sus paradas y el estado de cada pasajero tal como estaban la última vez
- Y los botones "Iniciar viaje", "Sube", "Baja" y "Finalizar viaje" están desactivados con el texto
  "Necesitas conexión para registrar cambios"
- Y al volver la conexión, la pantalla vuelve a consultar el viaje en curso y reactiva los botones

**CA-9. Solo se guardan los datos del conductor y se borran al salir**
- Dado cualquier rol, cuando usa la app con conexión, entonces el service worker no guarda respuestas de `/api` distintas de
  `/api/routes/mine` y `/api/routes/*/trips/current`
- Cuando el usuario cierra sesión, entonces se borran esas respuestas guardadas, para que otro usuario del mismo móvil no las
  vea sin conexión
- Y un usuario de la empresa B nunca ve datos guardados de la empresa A

### GPS del móvil

**CA-10. Enviar la posición**
- Dado un conductor asignado a la ruta con un viaje en curso
- Cuando envía `POST /api/routes/trips/{id}/position` con una posición válida
- Entonces recibe 204, el viaje guarda la posición con origen `Device`, y Admin y Office de su empresa reciben
  `PositionUpdated` con esa posición, los pasajeros a bordo, la siguiente parada y `Source` = `Device`
- Y los usuarios de la empresa B no reciben nada
- Y con coordenadas fuera de rango recibe 400; con precisión peor de 100 m o con `at` anterior a la última, 204 sin cambiar
  la posición
- Y otro conductor, otra empresa o un viaje terminado reciben 404; Admin u Office, 403; sin autenticar, 401

**CA-11. Compartir ubicación desde Mi ruta**
- Dado un viaje en curso en Mi ruta en un navegador con geolocalización
- Entonces se muestra el interruptor "Compartir mi ubicación", apagado
- Cuando lo enciende, entonces el navegador pide permiso; si lo concede, la app usa `watchPosition` (alta precisión) y envía
  como mucho una posición cada 10 s, y se ve "Ubicación compartida" con la hora del último envío
- Y si lo deniega o no hay GPS, el interruptor se apaga y aparece "No se pudo obtener tu ubicación. Revisa los permisos del
  navegador."
- Y sin conexión no se envía nada ni se acumulan posiciones; al volver, envía solo la siguiente
- Cuando finaliza el viaje, lo apaga, cambia de ruta o cierra sesión, entonces se deja de vigilar la posición
  (`clearWatch`) y no se envía nada más
- Y si la API responde 404 (la oficina finalizó el viaje), se apaga y la pantalla vuelve a consultar el viaje (spec 015, CA-6)

**CA-12. Convivencia con el simulador**
- Dado un viaje con posición `Device` de hace menos de 60 s, cuando corre el simulador, entonces no mueve ese viaje
- Dado que la última posición `Device` tiene más de 60 s, entonces el simulador vuelve a moverlo y la posición pasa a
  `Simulated`
- Y los viajes sin posiciones del móvil se siguen simulando como en la spec 007

**CA-13. Mapa en vivo**
- Dado el Mapa en vivo (spec 007), cuando llega una posición con `Source` = `Device`, entonces el marcador y la ficha del
  viaje lo indican con "GPS del móvil"; si es `Simulated`, no se indica nada

## Cambios en otras specs

- **Spec 007:** `TripPositionDto` gana `Source` y el simulador respeta las posiciones del móvil (CA-12). Sus tests no cambian:
  sin posiciones del móvil todo es igual.
- **Spec 010:** el host gana las cabeceras del CA-3.
- **Spec 015:** su "Fuera de alcance" decía "GPS real desde el móvil" y "Modo sin conexión"; esta spec cubre la parte mínima
  de ambos.

## Cómo enseñarlo en la demo

1. Abrir la URL de Render en un Android con Chrome, entrar como conductor y pulsar "Instalar app" (en iPhone, Compartir →
   Añadir a pantalla de inicio).
2. Abrir FleetFlow desde el icono: pantalla completa, sin barra del navegador.
3. Iniciar el viaje, encender "Compartir mi ubicación" y, en el portátil como oficina, ver el autocar moverse en el Mapa en
   vivo con "GPS del móvil".
4. Poner el móvil en modo avión: la app sigue abriendo y Mi ruta muestra los pasajeros con la franja "Sin conexión".

## Fuera de alcance

- Publicar en Google Play o App Store (se podría empaquetar más adelante con TWA o Capacitor sin rehacer la app).
- Notificaciones push.
- Registrar subidas y bajadas sin conexión con cola y sincronización posterior (conflictos con la oficina; se valora tras la
  demo).
- Enviar la posición con la app en segundo plano o la pantalla apagada: los navegadores, sobre todo iOS, no lo permiten. El
  conductor deja Mi ruta abierta.
- Mantener la pantalla encendida (Wake Lock) y guardar las teselas del mapa sin conexión.
- Modo sin conexión para Admin y Office.
