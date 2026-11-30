# Spec 004 · Facturación mensual con PDF y envío por correo

- **Estado:** Implementada
- **Módulo:** Billing (+ Notifications para el correo)
- **Rama:** feature/billing-facturacion
- **Tests:** `tests/Modules/FleetFlow.Modules.Billing.IntegrationTests` (CA-1 a CA-13), `tests/Modules/FleetFlow.Modules.Billing.UnitTests` (cálculo de importes) y `frontend/src/app/billing/invoices/*.spec.ts` (CA-14)

## Contexto

Una empresa de transporte cobra cada mes a sus **clientes** (un colegio, una empresa que lleva a sus trabajadores, un ayuntamiento...).
Hoy las facturas se hacen a mano en Word a principio de mes. Esta spec cubre la versión MVP:

1. La oficina da de alta a sus clientes con las **tarifas** que tiene contratadas.
2. El día 1 de cada mes un **job de Hangfire** genera las facturas del mes anterior de todas las empresas (también se puede lanzar a mano para un mes cerrado).
3. Cada factura se puede descargar en **PDF**.
4. Al emitirse, la factura se envía por **correo** al cliente con el PDF adjunto. El envío no se hace en la petición: Billing guarda un evento `InvoiceIssued` en su **Outbox** en la misma transacción que la factura, y el módulo Notifications lo consume y envía el correo (Mailpit en local).

Roles: **Admin** gestiona los datos fiscales y lanza la facturación; **Admin** y **Office** gestionan clientes y consultan/descargan facturas. **Driver** no tiene acceso.

## Suposiciones (decididas sin esperar; revisables)

- **S-1. Tarifas manuales.** Cada tarifa de un cliente tiene una cuota mensual fija (por ruta o servicio) y, opcionalmente, un precio por pasajero × número de pasajeros. El número de pasajeros lo introduce la oficina; cuando Routes publique pasajeros en sus `.Contracts`, se calculará solo. `RouteId` es opcional y solo se guarda como referencia.
- **S-2. IVA del 10 %** (transporte de viajeros en España), fijo en el MVP. Importes en euros, redondeo a 2 decimales (half away from zero) por línea.
- **S-3. Numeración** por empresa y año: `AAAA-NNNN` (p. ej. `2026-0001`), correlativa sin huecos dentro de la empresa.
- **S-4. Solo meses cerrados y recientes.** No se factura el mes en curso ni meses futuros, ni meses de hace más de 12 (las tarifas son las actuales). Una factura por cliente y mes: generar dos veces el mismo mes no duplica (idempotente).
- **S-5. Clientes sin tarifas** o con importe total 0 no generan factura.
- **S-6. PDF con QuestPDF** (licencia Community: gratuita para proyectos open source y empresas con menos de 1 M$ de facturación anual). El PDF no se guarda: se genera a partir de la factura cada vez que se pide (los datos de la factura son inmutables).
- **S-7. Los datos del emisor** (razón social, CIF, dirección) salen del **perfil de facturación** de la empresa, que se copia en la factura al emitirla. Sin perfil no se emiten facturas de esa empresa.

## Modelo y endpoints

| Método | Ruta | Rol | Descripción |
|---|---|---|---|
| GET | /api/billing/profile | Admin, Office | Datos fiscales del emisor (404 si no hay) |
| PUT | /api/billing/profile | Admin | Crea o actualiza los datos fiscales |
| GET | /api/billing/customers | Admin, Office | Clientes de la empresa, por nombre |
| GET | /api/billing/customers/{id} | Admin, Office | Detalle con tarifas |
| POST | /api/billing/customers | Admin, Office | Alta con tarifas. 201 + `Location` |
| PUT | /api/billing/customers/{id} | Admin, Office | Edición completa (reemplaza tarifas) |
| POST | /api/billing/invoices/generate | Admin | Genera las facturas de un mes cerrado `{ year, month }` para la empresa. 200 `{ created, skipped }` |
| GET | /api/billing/invoices?year=&month= | Admin, Office | Facturas de la empresa (filtro opcional por periodo), más recientes primero |
| GET | /api/billing/invoices/{id} | Admin, Office | Detalle con líneas |
| GET | /api/billing/invoices/{id}/pdf | Admin, Office | PDF (`application/pdf`, `factura-AAAA-NNNN.pdf`) |

**BillingProfile** (esquema `billing`): `TenantId` (PK), `LegalName` (obligatorio, máx. 200), `TaxId` (obligatorio, máx. 20), `Address` (obligatoria, máx. 300), `Email` (opcional).

**Customer**: `Id`, `TenantId`, `Name` (obligatorio, máx. 200, único por empresa sin distinguir mayúsculas → 409), `TaxId` (opcional, máx. 20), `Email` (obligatorio, formato válido: ahí se envían las facturas), `Address` (opcional), `Tariffs` (0..20).

**Tariff** (propiedad del cliente): `Description` (obligatoria, máx. 200), `RouteId` (Guid opcional), `MonthlyFee` y `PricePerPassenger` (0 a 1.000.000 €, máx. 2 decimales), `Passengers` (0..1000). Al menos uno de los importes > 0.

**Invoice**: `Id`, `TenantId`, `CustomerId`, `Number`, `Year`, `Month`, `IssuedAt`, emisor y cliente copiados (nombre, CIF, dirección, email), `Lines`, `Subtotal`, `VatRate` (0,10), `VatAmount`, `Total`. Índices únicos `(TenantId, CustomerId, Year, Month)` y `(TenantId, Number)`.

Líneas por tarifa: `"{Description} · cuota mensual {mes}/{año}"` (1 × `MonthlyFee`) si `MonthlyFee > 0`, y `"{Description} · pasajeros"` (`Passengers` × `PricePerPassenger`) si ambos > 0.

**Evento de integración** `InvoiceIssuedIntegrationEvent` (Billing.Contracts): `InvoiceId`, `TenantId`, `Number`, `CustomerName`, `CustomerEmail`, `Total`. Billing.Contracts expone además `IInvoiceDocuments.GetPdfAsync(tenantId, invoiceId)` para que Notifications adjunte el PDF sin conocer la implementación.

**Outbox** (SharedKernel + tabla `billing.outbox_messages`): el evento se guarda en la misma transacción que la factura. Un procesador en segundo plano lo entrega a los `IIntegrationEventHandler<T>` registrados, marca `ProcessedAt` y, si falla, guarda el error y reintenta (hasta 5 intentos).

**Job** `billing:monthly-invoices`: Hangfire, cron `0 6 1 * *` (día 1 a las 06:00, hora de Madrid). Genera el mes anterior para todas las empresas con perfil; si una empresa falla, sigue con las demás y el job termina en error para que Hangfire lo reintente (la generación es idempotente).

El procesador del Outbox reserva cada lote con `FOR UPDATE SKIP LOCKED`, así que con varias instancias de la API un correo no se envía dos veces.

## Criterios de aceptación

**CA-1. Perfil de facturación**
- Dado un Admin de la empresa A
- Cuando guarda sus datos fiscales y luego los consulta
- Entonces recibe 200 con los datos guardados; con datos vacíos recibe 400 con un error por campo; un usuario Office recibe 403 al guardarlos

**CA-2. Alta de cliente con tarifas**
- Dado un usuario de oficina de la empresa A
- Cuando da de alta un cliente con email y dos tarifas
- Entonces recibe 201 con el cliente y sus tarifas y una cabecera `Location`

**CA-3. Validación de clientes**
- Cuando da de alta un cliente sin nombre, con email inválido o con una tarifa con importes negativos o todos a 0
- Entonces recibe 400 con un error por campo inválido y no se crea nada

**CA-4. Nombre de cliente único por empresa**
- Dado que la empresa A ya tiene el cliente "Colegio Sol"
- Cuando da de alta otro "colegio sol"
- Entonces recibe 409 (la empresa B sí puede tener un "Colegio Sol")

**CA-5. Edición de cliente**
- Dado un cliente de la empresa A
- Cuando la oficina cambia su email y sus tarifas
- Entonces recibe 200 y el detalle devuelve los datos nuevos

**CA-6. Generación de facturas de un mes cerrado**
- Dada la empresa A con perfil y un cliente con tarifas de 1.000 € de cuota y 20 pasajeros × 15 €
- Cuando el Admin genera las facturas de octubre de 2026
- Entonces se crea una factura `2026-0001` con dos líneas, subtotal 1.300,00 €, IVA 130,00 € y total 1.430,00 €, y la respuesta indica `created = 1`

**CA-7. Idempotencia y numeración**
- Dado que octubre ya está facturado
- Cuando se vuelve a generar octubre y después noviembre con dos clientes
- Entonces octubre no se duplica (`created = 0`, `skipped = 1`) y las de noviembre son `2026-0002` y `2026-0003`
- Y los clientes sin tarifas no generan factura

**CA-8. Solo meses cerrados y perfil obligatorio**
- Cuando el Admin pide generar el mes en curso, un mes futuro o un mes inválido
- Entonces recibe 400
- Y si la empresa no tiene perfil de facturación, recibe 409 y no se crea nada

**CA-9. Listado y descarga del PDF**
- Dadas facturas de la empresa A
- Cuando la oficina pide el listado (con y sin filtro de periodo) y el PDF de una de ellas
- Entonces recibe las facturas más recientes primero, y un `application/pdf` válido (empieza por `%PDF`) con nombre `factura-2026-0001.pdf`

**CA-10. Aislamiento multiempresa**
- Dados clientes y facturas de la empresa A
- Cuando un usuario de la empresa B pide su detalle, su PDF, edita el cliente o lista
- Entonces recibe 404 (o un listado sin datos de A); y generar facturas en B no toca las de A

**CA-11. Seguridad por rol**
- Un usuario anónimo recibe 401 en todos los endpoints de Billing
- Un Driver, o un usuario sin `tenant_id`, recibe 403
- Un Office recibe 403 al generar facturas

**CA-12. Correo con el PDF mediante Outbox**
- Dado que se emite una factura para un cliente con email `colegio@example.com`
- Cuando el procesador del Outbox entrega el evento `InvoiceIssued`
- Entonces llega al servidor SMTP (Mailpit en local; un SMTP falso en memoria en los tests) un correo para `colegio@example.com` con asunto `Factura 2026-0001` y el PDF adjunto, y el mensaje del Outbox queda procesado

**CA-13. Job mensual de Hangfire**
- Dado el job recurrente `billing:monthly-invoices` registrado con cron `0 6 1 * *`
- Cuando se ejecuta el 1 de diciembre de 2026
- Entonces genera las facturas de noviembre de 2026 de todas las empresas con perfil, cada una con su propia numeración

**CA-14. Pantalla de facturas en Angular**
- Dado un usuario de oficina en el frontend
- Cuando abre la pantalla Facturas
- Entonces ve número, periodo, cliente y total de las facturas de su empresa, puede filtrar por periodo y descargar el PDF; un Admin puede lanzar la facturación del mes anterior
- (Se comprueba con tests unitarios del componente y del servicio.)

## Fuera de alcance

- Pantallas de clientes y perfil en Angular (en el MVP se dan de alta por API/Swagger o datos semilla).
- Rectificativas, anulación, cobros, remesas SEPA, Verifactu/TicketBAI.
- Cálculo automático por viajes o pasajeros reales (cuando Routes lo publique).
- Plantillas de correo personalizables y reenvío manual del correo.
- Guardar el PDF en un almacenamiento de ficheros.
