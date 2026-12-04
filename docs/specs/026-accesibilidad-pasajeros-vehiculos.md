# Spec 026 · Pasajeros con movilidad reducida y vehículos adaptados

- **Estado:** Propuesta (pendiente de que Juanfran la apruebe)
- **Módulo:** Fleet, Routes, Frontend
- **Rama:** feature/routes-accesibilidad
- **Tests:** por definir al aprobarla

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
