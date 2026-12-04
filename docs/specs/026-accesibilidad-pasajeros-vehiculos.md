# Spec 026 · Pasajeros con movilidad reducida y vehículos adaptados

- **Estado:** Implementada (PR #35)
- **Módulo:** Fleet, Routes, Frontend
- **Rama:** feature/routes-accesibilidad
- **Tests:** `tests/Modules/FleetFlow.Modules.Fleet.IntegrationTests/WheelchairSpacesTests.cs`, `tests/Modules/FleetFlow.Modules.Routes.IntegrationTests/AccessibilityTests.cs` y `*.accessibility.spec.ts` en `frontend/src/app`

## Contexto

En Torrent (Valencia) fallaron 3 de 6 líneas de un colegio de educación especial porque faltaban autobuses adaptados o
las rampas no funcionaban (Valencia Plaza, 2023; ver el estudio de mercado del 04/12/2026). Hoy FleetFlow no sabe qué
autocar tiene rampa ni qué pasajero va en silla de ruedas, así que la oficina puede asignar un vehículo que no sirve sin
darse cuenta. Esta spec lo hace visible y lo impide.

Roles: Admin y Office.

## Suposiciones (decididas sin esperar; revisables)

| Tema | Decisión | Motivo |
|---|---|---|
| Vehículo | Campo `WheelchairSpaces` (0-10, por defecto 0) | Un número es más útil que un sí/no: cuántas sillas caben |
| Pasajero | Campo `NeedsWheelchairSpace` (bool, por defecto `false`) | Lo mínimo; otras necesidades van en notas, fuera de esta spec |
| Regla | Bloquear (409) asignar a una ruta un vehículo con menos plazas de silla que pasajeros que las necesitan | Es un fallo de servicio, no un aviso |
| Al cambiar después | Si se da de alta un pasajero con silla y el vehículo ya no llega, se permite pero la ruta queda marcada "Sin plaza adaptada" | No bloquear el alta de un alumno |
| Comprobación entre módulos | Routes pregunta a Fleet por las plazas de silla con el contrato `.Contracts` existente | Regla 1 de arquitectura |

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| POST/PUT | /api/fleet/vehicles | Admin, Office | (spec 002) gana `wheelchairSpaces` |
| POST/PUT | /api/routes/{id}/passengers | Admin, Office | (spec 006) gana `needsWheelchairSpace` |
| PUT | /api/routes/{id}/assignment | Admin, Office | (spec 003) 409 si el vehículo no tiene plazas de silla suficientes |
| GET | /api/routes y /api/routes/{id} | Admin, Office | Ganan `accessibilityWarning` (bool) |

## Criterios de aceptación

**CA-1. Plazas de silla en el vehículo**
- Cuando la oficina da de alta un autocar con 2 plazas de silla, entonces el detalle devuelve `wheelchairSpaces = 2`; con 11 o -1, 400

**CA-2. Pasajero que necesita plaza**
- Cuando la oficina da de alta a un pasajero con `needsWheelchairSpace = true`, entonces el listado de pasajeros lo indica

**CA-3. Asignación bloqueada**
- Dada una ruta con 2 pasajeros que necesitan plaza de silla
- Cuando la oficina le asigna un autocar con 1 plaza de silla
- Entonces recibe 409 con el mensaje "El vehículo tiene 1 plaza adaptada y la ruta necesita 2" y la asignación no cambia

**CA-4. Asignación correcta**
- Dado el mismo caso con un autocar de 2 plazas de silla, entonces la asignación se guarda

**CA-5. Aviso tras un alta**
- Dada una ruta bien asignada
- Cuando se da de alta un pasajero más que necesita plaza y ya no caben
- Entonces el alta se guarda y la ruta devuelve `accessibilityWarning = true` hasta que se cambie el vehículo o el pasajero

**CA-6. Aislamiento**
- Un usuario de la empresa B recibe 404 en vehículos, rutas y pasajeros de A, como hoy

**CA-7. Pantalla**
- Entonces la ficha del vehículo muestra el icono de accesibilidad con el número de plazas, el pasajero muestra el mismo icono,
  y la ruta con `accessibilityWarning` sale con un chip ámbar "Sin plaza adaptada" en Rutas y en el panel de inicio

## Fuera de alcance

Revisión del estado de la rampa (puede ir como punto de la revisión de salida, spec 023), acompañantes, otras necesidades
especiales, informes para la administración.

## Tests

| CA | Test |
|---|---|
| CA-1 | `WheelchairSpacesTests.CA1_*` (alta con 2, por defecto 0 y edición, 11 y -1 → 400); `vehicles-page.accessibility.spec.ts` CA1_* |
| CA-2 | `AccessibilityTests.CA2_pasajero_dado_de_alta_con_silla_de_ruedas_sale_indicado_en_el_listado`; `route-editor-page.accessibility.spec.ts` CA2_* |
| CA-3 | `AccessibilityTests.CA3_asignar_un_autocar_con_menos_plazas_de_silla_de_las_necesarias_devuelve_409_y_no_cambia_nada` |
| CA-4 | `AccessibilityTests.CA4_asignar_un_autocar_con_plazas_de_silla_suficientes_se_guarda` |
| CA-5 | `AccessibilityTests.CA5_alta_de_un_pasajero_con_silla_que_ya_no_cabe_se_guarda_y_la_ruta_queda_avisada_hasta_cambiar_vehiculo_o_pasajero` |
| CA-6 | `AccessibilityTests.CA6_*` y `WheelchairSpacesTests.CA6_*` |
| CA-7 | `vehicles-page.accessibility.spec.ts`, `routes-page.accessibility.spec.ts`, `route-editor-page.accessibility.spec.ts`, `home-page.accessibility.spec.ts` (CA7_*) |

## Decisiones de implementación

- **El aviso se calcula al leer**, no se guarda: `GET /api/routes` y `/api/routes/{id}` cuentan los pasajeros activos con
  `needsWheelchairSpace` y preguntan a Fleet por las plazas del vehículo. Así desaparece solo al cambiar el vehículo, sus
  plazas en Flota o los pasajeros, sin eventos entre módulos.
- **Contrato**: `IVehicleDirectory.GetWheelchairSpacesAsync(ids)` en `Fleet.Contracts` (Routes ya solo depende de ese `.Contracts`).
  Un vehículo que no existe, está de baja o es de otra empresa cuenta como 0 plazas.
- **Sin vehículo asignado no hay aviso** (la ruta ya sale "Sin asignar").
- **El 409 solo se comprueba al cambiar de vehículo**: reasignar el mismo (p. ej. para cambiar solo el conductor) no se bloquea
  aunque la ruta esté avisada; así no se impide tocar una ruta que ya quedó sin plaza tras un alta (CA-5).
- La asignación bloquea la fila de la ruta (como la edición) para que nadie apunte a otro pasajero en silla entre la comprobación y el guardado.
- `needsWheelchairSpace` es opcional en el PUT de pasajero: si no llega, se conserva el valor actual (un cliente que solo cambia la parada no borra la marca). En el alta, si no llega, es `false`.
- Si la asignación llega con una `version` atrasada, se responde primero el 409 de edición simultánea, no el de plazas; y en pantalla el 409 "Sin plaza adaptada" no ofrece "Recargar".
- Mensaje con singular/plural: "1 plaza adaptada", "0 plazas adaptadas".
- Frontend: el formulario solo envía `wheelchairSpaces` si es mayor que 0 y `needsWheelchairSpace` si es `true` (la API asume
  0/false), columna "Accesible" en Flota, casilla "Necesita plaza de silla de ruedas" al apuntar, chip ámbar también en la
  ficha de la ruta y bloque "Rutas sin plaza adaptada" en el inicio (solo si hay alguna). Icono `wheelchair` propio.
- La edición de un pasajero existente desde la pantalla no existe todavía (solo alta y baja); la API sí acepta el campo en el PUT.
