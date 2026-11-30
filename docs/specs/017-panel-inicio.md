# Spec 017 · Panel de inicio y avisos

- **Estado:** Implementada
- **Módulo:** Frontend (Angular), sobre APIs existentes de Fleet, Routes, Incidents y Billing
- **Rama:** feat/017-panel-inicio
- **Tests:** `frontend/src/app/home/*.spec.ts`, `frontend/src/app/design/toast*.spec.ts`

## Contexto

Al entrar, la oficina no tiene una vista de conjunto: tiene que abrir Flota, Incidencias y Facturas por separado.
Para el día a día (y para la demo a ITEXON) hace falta un panel que diga de un vistazo cómo va la empresa hoy.
Además, las acciones (dar de alta un vehículo, reportar una incidencia...) no confirman nada: la tabla cambia sin avisar.

## Decisiones técnicas

| Tema | Decisión | Motivo |
|---|---|---|
| Ruta | `/inicio`, solo Admin y Office; primera opción del menú ("Inicio") | El conductor ya tiene su pantalla; el panel es de oficina |
| Página de inicio tras el login | **Se mantiene** `/flota` (spec 012) | Cambiarla obliga a cambiar tests de la spec 012; se propone a Juanfran en una spec aparte |
| Datos | Sin endpoint nuevo: el panel combina `GET /api/fleet/vehicles`, `GET /api/routes/trips/active`, `GET /api/incidents` y `GET /api/billing/invoices?year&month` (mes anterior, hora de Madrid) | Cero cambios en backend; cada fuente es independiente |
| Fallos | Si una fuente falla, su indicador muestra "—" y el resto del panel funciona | Un módulo caído no tumba el panel |
| Avisos | `ToastService` con signals y un contenedor en la estructura (`aria-live="polite"`); se cierran solos a los 4 s o con su botón | Sin librerías |

## Criterios de aceptación

**CA-1. Acceso**
- Dado un Admin u Office con sesión, cuando abre la app, entonces el menú empieza por "Inicio" y `/inicio` le muestra el panel
- Dado un Driver, entonces no ve "Inicio" y `/inicio` le lleva a su página de inicio

**CA-2. Indicadores**
- Dado datos de ejemplo, entonces el panel muestra: vehículos (y plazas), viajes en curso (y pasajeros a bordo), incidencias abiertas (y en curso) y lo facturado el mes anterior

**CA-3. Fuente caída**
- Dado que una de las cuatro fuentes responde con error, entonces su indicador muestra "—" y los demás muestran su valor

**CA-4. Viajes en curso**
- Dado viajes en curso, entonces se listan con ruta, hora de salida y pasajeros a bordo; sin viajes, se ve "No hay viajes en curso"

**CA-5. Incidencias por atender**
- Dado incidencias, entonces se listan como mucho 5 abiertas o en curso, de la más reciente a la más antigua, con su chip de estado; sin ninguna, se ve "Nada pendiente"

**CA-6. Avisos**
- Cuando se muestra un aviso, entonces aparece en una región `aria-live`, se puede cerrar con su botón y desaparece solo a los 4 segundos

**CA-7. Confirmaciones**
- Cuando se da de alta, edita o da de baja un vehículo, o se reporta una incidencia o cambia su estado, entonces se muestra un aviso de éxito

## Capturas

En [`docs/design/capturas-017/`](../design/capturas-017/).

## Fuera de alcance

- Gráficas históricas y endpoint agregado de estadísticas.
- Cambiar la página de inicio tras el login (propuesta aparte).
