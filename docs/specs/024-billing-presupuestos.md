# Spec 024 · Presupuestos de servicios discrecionales

- **Estado:** Propuesta (pendiente de que Juanfran la apruebe)
- **Módulo:** Billing, Notifications, Frontend
- **Rama:** feature/billing-presupuestos
- **Tests:** por definir al aprobarla

## Contexto

Además de las rutas fijas, las pymes de autocares viven del servicio discrecional: excursiones, bodas, traslados a un
aeropuerto. El flujo es presupuesto → aceptación → servicio → factura, y competidores como CIS-BUS Charter lo venden como
función principal (ver el estudio de mercado del 04/12/2026). FleetFlow solo factura tarifas mensuales (spec 004).

Esta spec añade presupuestos con PDF que se envían al cliente por correo, se marcan como aceptados o rechazados y, una vez
hecho el servicio, se convierten en factura con la misma numeración de la spec 004.

Roles: Admin y Office.

## Suposiciones (decididas sin esperar; revisables)

| Tema | Decisión | Motivo |
|---|---|---|
| Precio | Lo escribe la oficina: líneas con concepto, cantidad y precio unitario; IVA 10 % por defecto (transporte de viajeros), editable | No adivinar tarifas por km |
| Aceptación | La oficina la marca a mano cuando el cliente contesta | Un enlace de aceptación pública es otra spec |
| Numeración | Serie propia `P-AAAA-NNNN`, sin huecos por empresa y año | Separada de las facturas |
| Validez | 30 días por defecto; pasado ese plazo pasa a `Expired` | Práctica habitual |
| Factura | Al convertir se crea una factura con las mismas líneas en la serie de la spec 004 | Reutilizar PDF, correo y numeración |
| Asignación de autocar | Fuera de alcance | Encaja mejor con un futuro calendario de servicios |

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/billing/quotes?status=Sent | Admin, Office | Listado, del más reciente al más antiguo |
| POST | /api/billing/quotes | Admin, Office | Alta en `Draft`. 201 |
| PUT | /api/billing/quotes/{id} | Admin, Office | Edición, solo en `Draft` |
| POST | /api/billing/quotes/{id}/send | Admin, Office | Numera, genera el PDF y lo envía por correo al cliente. Pasa a `Sent` |
| POST | /api/billing/quotes/{id}/status | Admin, Office | `{ status: Accepted | Rejected }` |
| POST | /api/billing/quotes/{id}/invoice | Admin, Office | Convierte un `Accepted` en factura. 201 con el id de la factura |
| GET | /api/billing/quotes/{id}/pdf | Admin, Office | Descarga el PDF |

**Quote** (esquema `billing`, tabla `quotes`): `Id`, `TenantId`, `CustomerId` (cliente de la spec 004), `Number?`, `ServiceDate`,
`Origin`, `Destination` (obligatorios, máx. 200), `Passengers` (1-90), `Lines` (1-20: `Concept`, `Quantity` > 0, `UnitPrice` ≥ 0),
`VatRate` (0-21, por defecto 10), `ValidUntil`, `Status` (`Draft` → `Sent` → `Accepted` | `Rejected` | `Expired`; `Accepted` → `Invoiced`),
`InvoiceId?`. Importes con 2 decimales, redondeo por línea.

## Criterios de aceptación

**CA-1. Alta del presupuesto**
- Dado un cliente de la empresa A
- Cuando la oficina crea un presupuesto "Excursión a Teruel" con dos líneas y 50 pasajeros
- Entonces recibe 201 en `Draft` con base, IVA al 10 % y total calculados

**CA-2. Validación**
- Cuando falta el origen, no hay líneas, o una cantidad es 0, entonces 400 con un error por campo

**CA-3. Enviar**
- Dado un presupuesto en `Draft`
- Cuando se envía
- Entonces recibe el número `P-2026-0001`, se genera el PDF y, por Outbox, se envía al correo del cliente; pasa a `Sent` y ya no se puede editar (409)

**CA-4. Aceptar o rechazar**
- Dado un presupuesto `Sent`, cuando se marca `Accepted` o `Rejected`, entonces cambia de estado; desde `Draft` es 409

**CA-5. Caducidad**
- Dado un presupuesto `Sent` con `ValidUntil` ayer, cuando se consulta, entonces está `Expired` y no se puede aceptar (409)

**CA-6. Convertir en factura**
- Dado un presupuesto `Accepted`
- Cuando se convierte
- Entonces se crea una factura con las mismas líneas e importes y el siguiente número de la serie de facturas; el presupuesto pasa a `Invoiced`
- Y convertirlo otra vez devuelve 409

**CA-7. Numeración sin huecos**
- Dados dos envíos a la vez en la misma empresa, entonces reciben números consecutivos distintos

**CA-8. Aislamiento y permisos**
- Un usuario de la empresa B recibe 404 en un presupuesto de A; un Driver recibe 403

**CA-9. Pantalla**
- Dada la sección Facturas, entonces tiene una pestaña "Presupuestos" con listado y chips de estado, formulario con líneas y total en vivo,
  y botones Enviar, Aceptar, Rechazar y Facturar según el estado

## Fuera de alcance

Enlace público para que el cliente acepte, cálculo automático por kilómetros, asignar autocar y conductor al servicio,
Veri*factu, firma electrónica.
