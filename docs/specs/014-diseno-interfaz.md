# Spec 014 · Sistema de diseño e interfaz de FleetFlow

- **Estado:** Implementada
- **Módulo:** Frontend (Angular)
- **Ramas** (tres PR encadenadas para no pasar de 1.500 líneas cada una):
  1. `feat/014-diseno-base`: CA-1 a CA-3 (tokens, contraste AA, tema, componentes globales).
  2. `feat/014-diseno-estructura`: CA-4, CA-5 y CA-9 (barra lateral, cabecera, menú móvil, login y registro).
  3. `feat/014-diseno-pantallas`: CA-6 a CA-8 (Flota, Incidencias y Facturas).
- **Tests:** `frontend/src/app/design/*.spec.ts`, `frontend/src/app/app.shell.spec.ts`, `frontend/src/app/**/*.design.spec.ts`

## Contexto

Las pantallas funcionan, pero cada una trae sus propios colores sueltos (`#1d4ed8`, `#e5e7eb`...), la navegación es una barra superior
plana y no hay estados vacíos ni de carga cuidados. Para la demo a ITEXON (15-22/12/2026) la aplicación tiene que parecer un producto:
identidad visual propia, una estructura de "app de gestión" (barra lateral + cabecera) y componentes coherentes en todas las pantallas.

Afecta a todos los roles (Administración, Oficina y Conductor) y a las pantallas públicas de login y registro.

## Decisiones técnicas

| Tema | Decisión | Motivo |
|---|---|---|
| Librería | CSS propio con variables (`--ff-*`), sin Angular Material | Las pantallas ya son HTML semántico; Material obligaría a reescribir plantillas y tests y pesa más. Cero licencias |
| Paleta | Primario **petróleo** (`#0F766E`) + acento **ámbar autobús escolar** (`#F59E0B`) sobre neutros gris verdoso. Estados: éxito verde, aviso ámbar, error rojo, info azul | Propia y reconocible para transporte; evita el "azul por defecto" |
| Tipografía | Inter variable autoalojada con `@fontsource-variable/inter` (licencia OFL), cifras tabulares en tablas | Sin depender de Google Fonts en producción; legible en datos |
| Espaciado y forma | Escala de 4 px (`--ff-space-1..10`), radios 6/10/14 px, 3 sombras | Ritmo coherente entre pantallas |
| Tokens | `src/styles/_tokens.scss` (claro en `:root`, oscuro en el mixin `dark-tokens`); componentes globales en `src/styles/_components.scss` | Una sola fuente; las pantallas solo maquetan |
| Modo oscuro | Sigue al sistema; un botón de la cabecera lo fija en claro u oscuro y se guarda en `localStorage` (`fleetflow.theme`) | Barato con variables CSS |
| Layout | Con sesión: barra lateral (logo, menú con iconos, usuario y "Cerrar sesión") + cabecera (título, tema). En móvil (< 900 px) la barra lateral se abre con un botón de menú | Patrón esperado en un SaaS de gestión |
| Accesibilidad | Contraste WCAG AA (texto 4,5:1, bordes de campos 3:1) comprobado por test en ambos temas; foco visible; enlace "Saltar al contenido"; `aria-current` en el menú; `prefers-reduced-motion` | Requisito de calidad y de demo a un CTO |
| Iconos | SVG en línea (trazo de 24 px) en un componente `ff-icon`, sin librería | Sin dependencias; heredan el color |
| Mapa en vivo | Lo hace otra PR. Debe usar los tokens y `--ff-header-h` para su altura | Evitar conflictos |

## Criterios de aceptación

**CA-1. Tokens de diseño completos**
- Dado `src/styles/_tokens.scss`
- Cuando se leen los temas claro y oscuro
- Entonces ambos definen los mismos tokens de color obligatorios (fondo, superficie, texto, texto secundario, bordes, primario, acento, éxito, aviso, error, info y barra lateral)

**CA-2. Contraste AA en los dos temas**
- Dado cada par texto/fondo que usa la interfaz (texto sobre fondo y superficie, texto secundario, botón primario, enlaces, chips de estado, avisos, barra lateral)
- Cuando se calcula su contraste
- Entonces es al menos 4,5:1, y el borde de los campos contra la superficie es al menos 3:1

**CA-3. Tema claro/oscuro**
- Dado un usuario sin preferencia guardada
- Cuando abre la app, entonces no se fuerza tema (manda el sistema)
- Cuando pulsa el botón de tema, entonces `<html data-theme>` pasa a claro u oscuro (el contrario del efectivo) y se guarda en `fleetflow.theme`
- Y al recargar se aplica el tema guardado

**CA-4. Estructura con barra lateral y cabecera**
- Dado un usuario con sesión
- Cuando abre la app
- Entonces ve la barra lateral con el menú de su rol, su nombre, empresa y rol, la cabecera con el título de la pantalla y el botón de tema, un enlace "Saltar al contenido" y el enlace de la pantalla actual marcado con `aria-current="page"`
- Y sin sesión no hay barra lateral ni cabecera

**CA-5. Menú en móvil**
- Dado un usuario con sesión en una pantalla estrecha
- Cuando pulsa "Abrir menú"
- Entonces la barra lateral se abre y el botón indica `aria-expanded="true"`; al elegir una opción del menú se cierra

**CA-6. Estado de carga**
- Dado Flota, Incidencias o Facturas mientras la API no ha respondido
- Entonces se ve un esqueleto de carga anunciado como `role="status"` con el texto "Cargando…"

**CA-7. Estados vacíos**
- Dado Flota, Incidencias o Facturas sin datos
- Entonces se ve un estado vacío con icono, un título y una explicación de qué hacer

**CA-8. Resumen de cada pantalla**
- Dado Flota con vehículos, entonces muestra el número de vehículos y el total de plazas
- Dado Incidencias, entonces muestra cuántas están abiertas y en curso en el listado
- Dado Facturas, entonces muestra el número de facturas y el importe total del listado

**CA-9. Login con identidad de marca**
- Dado un visitante en `/login` o `/registro`
- Entonces ve el panel de marca de FleetFlow con el lema y las ventajas del producto junto al formulario

## Capturas

Antes y después en [`docs/design/capturas-014/`](../design/capturas-014/), hechas con Playwright y datos de ejemplo.

## Fuera de alcance

- Pantalla de Rutas y Mapa en vivo (otra PR; reutilizará estos tokens).
- Rediseño de los PDF de factura y de los correos.
- Internacionalización y logotipo definitivo (el actual es un monograma provisional).
