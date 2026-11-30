# Spec 018 · Clientes, tarifas y datos fiscales en la web

- **Estado:** Implementada
- **Módulo:** Frontend (Angular), sobre los endpoints de Billing (spec 004)
- **Rama:** feat/018-clientes-datos-fiscales
- **Tests:** `frontend/src/app/billing/customers/*.spec.ts`, `frontend/src/app/billing/profile/*.spec.ts`

## Contexto

La facturación mensual (spec 004) necesita clientes con tarifas y los datos fiscales de la empresa, pero hoy solo se pueden
dar de alta por API. Sin ellos "Facturar" devuelve un 409 y la oficina no sabe qué hacer. Esta spec da a la oficina las
pantallas para gestionarlos sin tocar el backend.

## Endpoints usados (ya existen)

| Método | Ruta | Rol |
|---|---|---|
| GET | /api/billing/customers | Admin, Office |
| POST | /api/billing/customers | Admin, Office |
| PUT | /api/billing/customers/{id} | Admin, Office |
| GET | /api/billing/profile | Admin, Office (404 si aún no hay datos) |
| PUT | /api/billing/profile | Admin |

## Decisiones técnicas

| Tema | Decisión | Motivo |
|---|---|---|
| Pantallas | `/clientes` y `/datos-fiscales`, ambas para Admin y Office; en el menú detrás de Facturas | Mismas políticas que el backend |
| Tarifas | Se editan dentro del cliente (lista de filas: descripción, cuota mensual, precio por pasajero, pasajeros); sin ruta asociada de momento | El backend reemplaza todas las tarifas al guardar |
| Importe mensual estimado | cuota + precio por pasajero × pasajeros, sumado por cliente | La misma fórmula que la factura (spec 004) |
| Validación | La del servidor manda: los mensajes del 400 se muestran tal cual; en el navegador solo lo básico (obligatorios, email) | Una sola fuente de reglas |
| Datos fiscales para Office | Se ven en solo lectura, con aviso de que solo un administrador puede cambiarlos | El PUT es solo de Admin |
| Baja de clientes | Fuera de alcance | El backend no tiene endpoint de borrado |

## Criterios de aceptación

**CA-1. Acceso**: Admin y Office ven "Clientes" y "Datos fiscales" en el menú; `/clientes` y `/datos-fiscales` exigen esos roles.

**CA-2. Listado**: dado clientes con tarifas, se listan con nombre, CIF, email, número de tarifas e importe mensual estimado, y un resumen con el número de clientes y la facturación mensual estimada total.

**CA-3. Alta con tarifas**: cuando se rellena el cliente, se añaden tarifas con "Añadir tarifa" y se pulsa "Guardar cliente", entonces se envía el cliente con sus tarifas, se avisa "Cliente … guardado." y se recarga el listado.

**CA-4. Edición**: "Editar" carga el cliente y sus tarifas en el formulario; "Quitar" elimina una tarifa; al guardar se llama al PUT del cliente.

**CA-5. Errores**: un 400 muestra los mensajes del servidor; un 409 muestra "Ya existe un cliente con ese nombre.".

**CA-6. Carga y vacío**: mientras carga se ve el esqueleto; sin clientes, el estado vacío explica que hacen falta para facturar.

**CA-7. Datos fiscales**: sin datos (404) se avisa "Completa los datos fiscales para poder facturar." con el formulario vacío; con datos, se muestran; un Admin los guarda (PUT) y ve un aviso; un Office los ve en solo lectura con el aviso "Solo un administrador puede cambiarlos.".

## Capturas

En [`docs/design/capturas-018/`](../design/capturas-018/).

## Fuera de alcance

- Dar de baja clientes y asociar tarifas a rutas.
