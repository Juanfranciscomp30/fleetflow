# Spec 011 · Datos de ejemplo para la demo

- **Estado:** Implementada
- **Módulo:** Herramienta `tools/FleetFlow.DemoSeed` (usa la API pública de Tenants, Fleet, Routes, Incidents y Billing)
- **Ampliación (08/12/2026):** datos de las specs 021, 022, 024 y 026 (CA-10 a CA-13), pedida por Juanfran para la demo
- **Rama:** feature/demo-datos-ejemplo
- **Tests:** `tests/FleetFlow.IntegrationTests/DemoSeed`

## Contexto

Para la demo con Angel Arcos (ITEXON) la aplicación tiene que abrirse con una empresa creíble y datos en todas las pantallas, no vacía. El cargador llama a la API pública (igual que el frontend), así no toca el código interno de ningún módulo y sirve igual en local que contra Render.

Uso:

```powershell
dotnet run --project tools/FleetFlow.DemoSeed -- https://fleetflow-XXXX.onrender.com
dotnet run --project tools/FleetFlow.DemoSeed -- http://localhost:8080
```

La contraseña de los usuarios de demo sale de la variable `DEMO_PASSWORD` y, si no existe, es `Demo2026!`.

## Datos que crea

| Qué | Datos |
|---|---|
| Empresa | Autocares Demo S.L., CIF `B12345674` |
| Usuarios | `admin@autocaresdemo.es` (Admin, Ana Martín), `oficina@autocaresdemo.es` (Office, Luis Gómez), `conductor@autocaresdemo.es` (Driver, Marta Ruiz) |
| Perfil de facturación | Autocares Demo S.L., Av. del Puerto 12, 46024 Valencia |
| Autocares | `1234KLM` Mercedes-Benz Tourismo (55 plazas), `5678LMN` Irizar i6 (59), `9012MNP` Setra S 515 HD (50), `3456NPR` Iveco Crossway (39) |
| Incidencias | Avería del aire acondicionado en `1234KLM` (abierta), retraso por obras en `5678LMN` (en curso), mochila olvidada en `9012MNP` (resuelta) |
| Rutas | "Colegio San José – mañana": 4 paradas en Valencia de 07:45 a 08:30, con `1234KLM` y la conductora Marta Ruiz. "Polígono Las Torres – turno de mañana": 3 paradas de Burjassot a Paterna de 06:30 a 07:00, con `5678LMN` |
| Pasajeros | 3 alumnos en cada una de las 3 primeras paradas de la ruta escolar (9) y 2 trabajadores en cada una de las 2 primeras paradas del polígono (4) |
| Viaje en curso | Un viaje de "Colegio San José – mañana" iniciado, con los 3 alumnos de la primera parada a bordo, para que el panel de viajes y el mapa tengan algo que mostrar |
| Clientes con tarifa | Colegio San José (cuota mensual 1.850 €), Polígono Las Torres (cuota 1.200 € + 15 € por trabajador, 40 trabajadores) |

| Plazas de silla de ruedas (spec 026) | `1234KLM` tiene 2 plazas para silla de ruedas, y Hugo Ferrer (ruta escolar) necesita una |
| Documentos con caducidad (spec 022) | 7 de vehículo y 2 de la conductora, con fechas relativas al día en que se ejecuta el cargador para que el semáforo salga en los tres colores: seguro de `3456NPR` caducado hace 3 días; ITV de `3456NPR` (9 días), ITV de `1234KLM` (12), tacógrafo de `5678LMN` (25) y CAP de la conductora (20) por renovar; el resto al día |
| Presupuestos (spec 024) | Excursión a la Albufera para el Colegio San José (borrador), traslado del aeropuerto de Manises a un hotel para el Polígono Las Torres (enviado) y excursión al Parque Warner para el Colegio San José (aceptado) |
| Enlace de seguimiento (spec 021) | Lucía Navarro (ruta escolar) tiene un enlace para su familia. El cargador escribe la URL en la consola solo cuando lo crea: si ya existe no se puede volver a mostrar (solo se guarda su hash) y no se cambia, para no romper un enlace ya compartido |

Los clientes usan correos `@example.com`, que nunca reciben nada, para que generar facturas en la demo no envíe correos reales.

## Criterios de aceptación

**CA-1. Crea la empresa y su administrador**
- Dada una API sin la empresa de demo
- Cuando ejecuto el cargador
- Entonces puedo iniciar sesión con `admin@autocaresdemo.es` y `GET /api/me` devuelve la empresa "Autocares Demo S.L." con rol Admin.

**CA-2. Crea los usuarios de oficina y conductor**
- Cuando ejecuto el cargador
- Entonces `GET /api/users` devuelve los 3 usuarios con los roles Admin, Office y Driver.

**CA-3. Crea los 4 autocares**
- Cuando ejecuto el cargador
- Entonces `GET /api/fleet/vehicles` devuelve las 4 matrículas de la tabla.

**CA-4. Crea 3 incidencias en estados distintos**
- Cuando ejecuto el cargador
- Entonces `GET /api/incidents` devuelve 3 incidencias, una abierta, una en curso y una resuelta, cada una asociada a su autocar.

**CA-5. Crea el perfil de facturación y 2 clientes con tarifa**
- Cuando ejecuto el cargador
- Entonces `GET /api/billing/profile` devuelve el perfil y `GET /api/billing/customers` devuelve los 2 clientes, cada uno con al menos una tarifa.

**CA-6. Se puede ejecutar varias veces sin duplicar**
- Dado que el cargador ya se ejecutó
- Cuando lo ejecuto otra vez
- Entonces termina sin error y sigue habiendo exactamente 3 usuarios, 4 autocares, 3 incidencias, 2 clientes, 2 rutas, los mismos pasajeros y un solo viaje en curso, 9 documentos, 3 presupuestos y un solo pasajero con enlace de seguimiento.

**CA-7. Crea 2 rutas con paradas y asignación**
- Cuando ejecuto el cargador
- Entonces `GET /api/routes` devuelve "Colegio San José – mañana" con 4 paradas, el autocar `1234KLM` y la conductora asignados, y "Polígono Las Torres – turno de mañana" con 3 paradas y el autocar `5678LMN`.

**CA-8. Crea pasajeros en las paradas de cada ruta**
- Cuando ejecuto el cargador
- Entonces la ruta escolar tiene 9 pasajeros repartidos en sus paradas 1, 2 y 3, y la del polígono 4 pasajeros en sus paradas 1 y 2.

**CA-9. Deja un viaje en curso con pasajeros a bordo**
- Cuando ejecuto el cargador
- Entonces `GET /api/routes/trips/active` devuelve un único viaje, de "Colegio San José – mañana", con su autocar y 3 pasajeros a bordo.

**CA-10. Deja un autocar adaptado y un pasajero en silla de ruedas**
- Cuando ejecuto el cargador
- Entonces `1234KLM` tiene 2 plazas de silla de ruedas y, en la ruta escolar, solo Hugo Ferrer necesita una.

**CA-11. Crea documentos con caducidad en los tres colores del semáforo**
- Cuando ejecuto el cargador
- Entonces `GET /api/fleet/documents` devuelve 9 documentos (2 de la conductora), con al menos uno caducado, uno por renovar y uno al día.

**CA-12. Crea 3 presupuestos en estados distintos**
- Cuando ejecuto el cargador
- Entonces `GET /api/billing/quotes` devuelve 3 presupuestos: uno en borrador, uno enviado y uno aceptado.

**CA-13. Da a una familia su enlace de seguimiento**
- Dado que Lucía Navarro no tiene enlace activo (primera ejecución, o la oficina lo revocó)
- Cuando ejecuto el cargador
- Entonces Lucía Navarro tiene un enlace de seguimiento activo, el cargador devuelve su URL (`/seguimiento/...`) y esa URL abre los datos públicos del seguimiento.

## Fuera de alcance

- Avisos de retraso a las familias (spec 025) y revisiones de salida (spec 023): mandan correos o dependen del viaje del día; se enseñan en directo.
- Posiciones GPS simuladas: las genera el mapa en vivo, no el cargador.
- Facturas ya generadas: en la demo se generan en directo desde la pantalla de facturación.
- Borrar o reiniciar los datos de demo.
