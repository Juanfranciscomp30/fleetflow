# Spec 016 · Pantalla de Rutas para la oficina: paradas en el mapa, asignación y pasajeros

- **Estado:** Implementada
- **Módulo:** Routes (frontend)
- **Rama:** feature/routes-pantalla-rutas
- **Tests:** `frontend/src/app/routes/routes-list/*.spec.ts` (CA-1 a CA-6), `frontend/src/app/app.spec.ts` y `frontend/src/app/core/auth.guard.spec.ts` (CA-7)

## Contexto

La API de rutas (spec 003) y de pasajeros (spec 006) ya permite dar de alta rutas con paradas, asignarles vehículo y
conductor y apuntar pasajeros a cada parada, pero hoy solo se puede hacer con la API. Para la demo, la oficina necesita una
pantalla donde crear una ruta pinchando sus paradas en el mapa, asignarle autobús y conductor y apuntar a los pasajeros.
Con eso, el conductor la ve en **Mi ruta** (spec 015) y la oficina la sigue en el **Mapa en vivo** (spec 007).

Roles: **Admin** y **Office** (las mismas políticas que la API). No hay cambios en el backend.

## Modelo y endpoints (ya existentes)

| Método | Ruta | Uso en la pantalla |
|---|---|---|
| GET | /api/routes | Listado (`RouteSummaryDto`: nombre, nº de paradas, vehículo y conductor) |
| GET · POST · PUT · DELETE | /api/routes/{id} | Detalle con `version`, alta, edición (con `version`) y baja |
| PUT | /api/routes/{id}/assignment | Vehículo y conductor (con `version`; `null` quita) |
| GET · POST · DELETE | /api/routes/{id}/passengers[/{passengerId}] | Pasajeros de la ruta y su parada |
| GET | /api/fleet/vehicles | Vehículos para elegir (matrícula) |
| GET | /api/users | Usuarios de la empresa; solo los de rol `Driver` se ofrecen como conductor |

Reglas que la pantalla comprueba antes de enviar (las mismas de la spec 003): nombre obligatorio (máx. 100), entre 2 y 50
paradas, cada parada con nombre (máx. 100) y coordenadas. El orden de la lista es el orden de paso.

Pantallas: **Rutas** (`/rutas`, en el menú de Admin y Office justo después de Flota) y el editor de una ruta
(`/rutas/nueva` y `/rutas/{id}`).

## Criterios de aceptación

**CA-1. Listado**
- Dado un usuario de oficina
- Cuando abre **Rutas**
- Entonces ve cada ruta con su número de paradas, la matrícula del vehículo y el nombre del conductor (o "Sin asignar")
- Y si no hay rutas, un estado vacío con el botón "Nueva ruta"; si falla la carga, el error y "Reintentar", que también vuelve a pedir vehículos y conductores

**CA-2. Alta pinchando en el mapa**
- Dado el editor de una ruta nueva
- Cuando la oficina escribe el nombre y pincha en el mapa
- Entonces cada pinchazo añade una parada al final con esas coordenadas y un nombre provisional ("Parada N") que se puede cambiar, junto con la hora opcional
- Y "Guardar" está desactivado mientras falte el nombre o haya menos de 2 paradas o una sin nombre
- Y una parada pinchada tras desplazar el mapa más allá del borde del mundo guarda una longitud válida (−180..180)
- Y los nombres provisionales no se repiten aunque se quiten paradas o se reabra la ruta
- Y al guardar se llama a `POST /api/routes` con las paradas en orden y se pasa al editor de la ruta creada

**CA-3. Edición de paradas**
- Dada una ruta existente
- Cuando la oficina la renombra, sube o baja paradas, quita una o añade otra
- Entonces "Guardar" llama a `PUT /api/routes/{id}` con las paradas en el nuevo orden, las existentes con su `id`, y la `version` que se cargó
- Y si la API responde 409 (nombre repetido, ruta cambiada por otra persona o parada con pasajeros) se muestra su mensaje sin perder los cambios, con "Recargar" para traer la versión actual de la ruta
- Y si responde 400, se muestran sus errores
- Y mientras se carga la ruta no se pueden añadir paradas, guardar ni asignar (nunca se envía sin `version`), mientras se guarda no se añaden ni editan paradas, guardar no cambia el vehículo o conductor elegidos sin asignar ni los segundos de una hora que no se tocó; si la carga falla, no se muestra el editor sino "Reintentar"

**CA-4. Vehículo y conductor**
- Dada una ruta guardada
- Cuando la oficina elige un vehículo (por matrícula) y un conductor (solo usuarios con rol Driver) o "Sin asignar"
- Entonces "Asignar" llama a `PUT /api/routes/{id}/assignment` con ambos Ids (o `null`) y la `version` actual, y la pantalla toma la versión nueva
- Y si no se pudieron cargar los vehículos o los conductores, el selector conserva el que ya está asignado

**CA-5. Pasajeros**
- Dada una ruta guardada
- Cuando la oficina apunta un pasajero con su nombre y su parada, o quita uno
- Entonces se llama a `POST` o `DELETE /api/routes/{id}/passengers` y la lista, ordenada por parada y con el nombre de su parada, se actualiza (también si se apunta o se quita a alguien mientras se recarga); si no se pueden cargar, se dice y se ofrece "Reintentar" en lugar de "no hay pasajeros"

**CA-6. Baja**
- Cuando la oficina pulsa "Dar de baja" y lo confirma en la propia pantalla
- Entonces se llama a `DELETE /api/routes/{id}` y vuelve al listado
- Y si la API responde 409 (viaje en curso) se muestra el mensaje y la ruta sigue

**CA-7. Menú y acceso**
- Admin y Office ven "Rutas" en el menú, después de "Flota"
- Un conductor que abre `/rutas` vuelve a su página de inicio

## Cambio en la spec 012

El menú de Admin y Office de la spec 012 (CA-11) incluye ahora "Rutas" tras "Flota". Se actualizan ese criterio y su test.

## Fuera de alcance

- Buscar direcciones (geocodificación): las paradas se colocan pinchando en el mapa.
- Arrastrar los marcadores de las paradas; el orden se cambia con los botones de subir y bajar.
- Editar el nombre o la parada de un pasajero ya apuntado (se quita y se vuelve a apuntar).
