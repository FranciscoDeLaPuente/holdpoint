---
title: "DESIGN: Holdpoint"
status: final
created: 2026-11-27
updated: 2026-11-28
sources:
  - ../../prds/prd-holdpoint-2026-11-26/prd.md
  - ../../prds/prd-holdpoint-2026-11-26/addendum.md
name: Holdpoint
description: Panel web de escritorio de Holdpoint, dirección «Consola». Denso y técnico, neutros, monoespaciada para herramientas y argumentos, y color solo para los estados. Componentes propios sin librería, con catálogo en Storybook (arquitectura, AD-23); estos tokens son la fuente del tema.
colors:
  # Modo claro
  fondo: '#F4F5F7'
  superficie: '#FFFFFF'
  borde: '#D8DBE0'
  borde-control: '#7C8591'
  texto: '#1B1F24'
  texto-tenue: '#5B6470'
  codigo-fondo: '#EEF0F3'
  acento: '#2F5FD0'
  sobre-acento: '#FFFFFF'
  encaja: '#14753A'
  encaja-fondo: '#E3F4E9'
  no-encaja: '#B42318'
  no-encaja-fondo: '#FDE8E6'
  no-disponible: '#8A5A00'
  no-disponible-fondo: '#FBF0D6'
  urgente: '#B42318'
  sobre-urgente: '#FFFFFF'
  # Modo oscuro
  fondo-oscuro: '#0E1013'
  superficie-oscuro: '#15181C'
  borde-oscuro: '#2A2F36'
  borde-control-oscuro: '#646D78'
  texto-oscuro: '#E6E8EB'
  texto-tenue-oscuro: '#8B94A0'
  codigo-fondo-oscuro: '#1C2026'
  acento-oscuro: '#6C92F0'
  sobre-acento-oscuro: '#0E1013'
  encaja-oscuro: '#4CC27A'
  encaja-fondo-oscuro: '#12281B'
  no-encaja-oscuro: '#FF7B70'
  no-encaja-fondo-oscuro: '#34161A'
  no-disponible-oscuro: '#E5B04A'
  no-disponible-fondo-oscuro: '#33270D'
  urgente-oscuro: '#FF7B70'
  sobre-urgente-oscuro: '#0E1013'
typography:
  cuerpo:
    fontFamily: 'system-ui, -apple-system, "Segoe UI", sans-serif'
    fontSize: 13px
    fontWeight: '400'
    lineHeight: '1.4'
  cuerpo-peticion:
    fontFamily: 'system-ui, -apple-system, "Segoe UI", sans-serif'
    fontSize: 13px
    fontWeight: '400'
    lineHeight: '1.55'
  meta:
    fontFamily: 'system-ui, -apple-system, "Segoe UI", sans-serif'
    fontSize: 12px
    fontWeight: '400'
    lineHeight: '1.4'
  titulo-pantalla:
    fontFamily: 'system-ui, -apple-system, "Segoe UI", sans-serif'
    fontSize: 16px
    fontWeight: '700'
    lineHeight: '1.3'
  etiqueta-seccion:
    fontFamily: 'system-ui, -apple-system, "Segoe UI", sans-serif'
    fontSize: 11px
    fontWeight: '400'
    letterSpacing: 0.08em
  insignia:
    fontFamily: 'system-ui, -apple-system, "Segoe UI", sans-serif'
    fontSize: 11px
    fontWeight: '700'
  herramienta:
    fontFamily: 'ui-monospace, Menlo, Consolas, monospace'
    fontSize: 14px
    fontWeight: '600'
  codigo:
    fontFamily: 'ui-monospace, Menlo, Consolas, monospace'
    fontSize: 12px
    fontWeight: '400'
    lineHeight: '1.5'
  cuenta-atras:
    fontFamily: 'ui-monospace, Menlo, Consolas, monospace'
    fontSize: 15px
    fontWeight: '600'
rounded:
  xs: 3px
  sm: 4px
  md: 6px
  full: 9999px
spacing:
  '1': 4px
  '2': 8px
  '3': 12px
  '4': 16px
  '5': 20px
  '6': 24px
  peticion-relleno: 10px 12px
  peticion-hueco: 9px
  navegacion-ancho: 184px
  ancho-minimo: 1024px
  ancho-maximo: 1280px
components:
  foco:
    outline: '2px solid {colors.acento}'
    outline-offset: 2px
  navegacion-elemento-activo:
    background: '{colors.codigo-fondo}'
    foreground: '{colors.texto}'
    indicator: 'barra interior de 2px en {colors.acento}'
    radius: '{rounded.sm}'
  insignia-contador:
    background: '{colors.urgente}'
    foreground: '{colors.sobre-urgente}'
    typography: '{typography.insignia}'
    radius: '{rounded.full}'
  boton-principal:
    background: '{colors.acento}'
    foreground: '{colors.sobre-acento}'
    radius: '{rounded.sm}'
  boton-secundario:
    background: '{colors.superficie}'
    foreground: '{colors.texto}'
    border: '1px solid {colors.borde-control}'
    radius: '{rounded.sm}'
  boton-peligro:
    background: '{colors.superficie}'
    foreground: '{colors.no-encaja}'
    border: '1px solid {colors.no-encaja}'
    radius: '{rounded.sm}'
  campo-texto:
    background: '{colors.superficie}'
    foreground: '{colors.texto}'
    border: '1px solid {colors.borde-control}'
    focus-border: '{colors.acento}'
    error-border: '{colors.no-encaja}'
    radius: '{rounded.sm}'
  fila-peticion:
    background: '{colors.superficie}'
    border: '1px solid {colors.borde}'
    radius: '{rounded.md}'
    padding: '{spacing.peticion-relleno}'
    gap: '{spacing.peticion-hueco}'
    typography: '{typography.cuerpo-peticion}'
  fila-peticion-urgente:
    border: '1px solid {colors.urgente}'
    indicator: 'barra interior de 3px en {colors.urgente}'
  fila-peticion-resaltada:
    border: '2px solid {colors.acento}'
    label: 'Desde el aviso, en {typography.meta} y {colors.acento}'
  fila-peticion-resuelta:
    background: 'transparent'
    border: '1px dashed {colors.borde}'
    foreground: '{colors.texto-tenue}'
  bloque-codigo:
    background: '{colors.codigo-fondo}'
    typography: '{typography.codigo}'
    radius: '{rounded.sm}'
  insignia-veredicto-encaja:
    background: '{colors.encaja-fondo}'
    foreground: '{colors.encaja}'
    radius: '{rounded.xs}'
    icon: '✔'
  insignia-veredicto-no-encaja:
    background: '{colors.no-encaja-fondo}'
    foreground: '{colors.no-encaja}'
    radius: '{rounded.xs}'
    icon: '✖'
  insignia-veredicto-no-disponible:
    background: '{colors.no-disponible-fondo}'
    foreground: '{colors.no-disponible}'
    radius: '{rounded.xs}'
    icon: '?'
  etiqueta-politica:
    background: 'transparent'
    foreground: '{colors.texto-tenue}'
    border: '1px solid {colors.borde}'
    radius: '{rounded.xs}'
  marca-politica:
    foreground: '{colors.texto-tenue}'
    typography: '{typography.meta}'
  cuenta-atras-urgente:
    foreground: '{colors.urgente}'
    typography: '{typography.cuenta-atras}'
    icon: '⏱'
  indicador-en-vivo:
    foreground: '{colors.encaja}'
    icon: '●'
  indicador-reconectando:
    foreground: '{colors.no-disponible}'
    icon: '●'
  estado-pendiente:
    foreground: '{colors.acento}'
  estado-aprobada:
    foreground: '{colors.encaja}'
    icon: '✔'
  estado-rechazada:
    foreground: '{colors.no-encaja}'
    icon: '✖'
  estado-caducada:
    foreground: '{colors.texto-tenue}'
    icon: '⏱'
  estado-cancelada-por-el-agente:
    foreground: '{colors.texto-tenue}'
    icon: '⊘'
---

## Brand & Style

Holdpoint es una torre de control: el panel sirve para vigilar agentes a ratos y decidir rápido con contexto. La dirección elegida es **Consola**, densa y técnica, cercana a Grafana o Linear: neutros en todo el chrome, monoespaciada solo para lo que viene del agente (herramienta y argumentos) y color reservado a los estados. Sin ilustraciones, degradados ni adornos. Se descartaron las direcciones Sereno y Torre por ser menos densas.

Componentes propios sin librería, con catálogo en Storybook ([arquitectura, AD-23](../../architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-23--panel-por-componentes-reutilizables)); estos tokens son la fuente del tema.

Maquetas, en claro y oscuro:

- Dirección Consola: [claro](mockups/direction-consola.html) · [oscuro](mockups/direction-consola-oscuro.html). Es histórica: sirvió para elegir la dirección y no se mantiene; donde difiera de las maquetas clave o de EXPERIENCE.md (rutas, textos, orden), mandan estas.
- Entrar: [claro](mockups/key-login.html) · [oscuro](mockups/key-login-oscuro.html).
- Bandeja: [claro](mockups/key-inbox.html) · [oscuro](mockups/key-inbox-oscuro.html).
- Sesiones: [claro](mockups/key-sessions.html) · [oscuro](mockups/key-sessions-oscuro.html).
- Sesión: [claro](mockups/key-session.html) · [oscuro](mockups/key-session-oscuro.html).
- Servidores y alta: [claro](mockups/key-servers.html) · [oscuro](mockups/key-servers-oscuro.html).
- Servidor: [claro](mockups/key-server.html) · [oscuro](mockups/key-server-oscuro.html).
- Ajustes: [claro](mockups/key-settings.html) · [oscuro](mockups/key-settings-oscuro.html).

Si una maqueta contradice DESIGN.md o EXPERIENCE.md, mandan los documentos.

## Colors

Cada token tiene pareja oscura (sufijo `-oscuro`); el modo sigue a `prefers-color-scheme`.

- **Neutros** (`fondo`, `superficie`, `borde`, `texto`, `texto-tenue`, `codigo-fondo`): chrome, filas y bloques de argumentos. `{colors.borde}` es decorativo (separadores y filas); el límite de campos, selectores y botones secundarios usa `{colors.borde-control}`.
- **Acento** (`{colors.acento}`): acción principal (Aprobar), foco, elemento activo de la navegación, estado pendiente y resalte de la petición abierta desde un aviso. Nunca decorativo.
- **Veredicto del supervisor:** encaja (`{colors.encaja}` sobre `{colors.encaja-fondo}`), no encaja (`{colors.no-encaja}` sobre `{colors.no-encaja-fondo}`) y no disponible (`{colors.no-disponible}` sobre `{colors.no-disponible-fondo}`).
- **Urgencia** (`{colors.urgente}`): petición a punto de caducar e insignia del contador. Comparte tono con «no encaja» porque los dos piden atención; los separan el icono y el texto.
- **Estados de la llamada retenida:** pendiente en acento, aprobada en `encaja`, rechazada en `no-encaja`, caducada y cancelada por el agente en `texto-tenue`.

**Contraste (WCAG 2.2 AA, comprobado):**

| Combinación | Claro | Oscuro |
| --- | --- | --- |
| Texto sobre fondo | 15,2:1 | 15,5:1 |
| Texto tenue sobre fondo | 5,5:1 | 6,2:1 |
| Cada veredicto sobre su fondo | 5,1-5,6:1 | 6,5-7,4:1 |
| Texto del botón principal | 5,7:1 | 6,4:1 |
| `borde-control` sobre superficie | 3,7:1 | 3,4:1 |

En oscuro, `sobre-acento-oscuro` y `sobre-urgente-oscuro` son casi negros: el blanco no llega a AA sobre esos fondos.

## Typography

Fuente del sistema para la interfaz y monoespaciada del sistema para herramientas, argumentos, respuestas, identificadores de agente y cuenta atrás. Sin fuentes web.

| Token | Uso |
| --- | --- |
| `{typography.cuerpo}` | Texto general, tablas, formularios |
| `{typography.cuerpo-peticion}` | Dentro de cada petición de la Bandeja y de cada llamada de la Sesión |
| `{typography.meta}` | Agente, objetivo, explicación del veredicto, horas, marcas |
| `{typography.titulo-pantalla}` | Un `h1` por pantalla |
| `{typography.etiqueta-seccion}` | Separadores en mayúsculas («Resueltas») |
| `{typography.herramienta}` | Nombre de la herramienta |
| `{typography.codigo}` | Argumentos y respuestas |
| `{typography.cuenta-atras}` | Tiempo restante |
| `{typography.insignia}` | Número del contador |

**Interlineado dentro de la petición:** algo mayor que en el resto de la página (1,55 frente a 1,4; hasta 1,7 si la densidad lo pide), con más espacio entre bloques (meta, argumentos, veredicto). La página sigue densa; la petición, que se lee con calma, respira.

## Layout & Spacing

Escala de 4 px (`{spacing.1}` a `{spacing.6}`). La petición es la única excepción: relleno `{spacing.peticion-relleno}` y hueco `{spacing.peticion-hueco}`, para el interlineado mayor. Navegación lateral fija de `{spacing.navegacion-ancho}`, con el usuario, sus roles y «Salir» abajo. Contenido con relleno de `{spacing.4}` × `{spacing.5}`, entre `{spacing.ancho-minimo}` y `{spacing.ancho-maximo}`. Peticiones apiladas en una columna, a `{spacing.2}` unas de otras. Por debajo del ancho mínimo solo tiene que poder leerse (con scroll horizontal).

## Elevation & Depth

Plano, sin sombras. La jerarquía la dan el borde, el cambio de superficie (`fondo` frente a `superficie`) y las barras interiores de color: 2 px de acento en la navegación activa y 3 px de urgente en la petición urgente.

## Shapes

Esquinas pequeñas, de herramienta: `{rounded.xs}` para veredicto y etiqueta de política, `{rounded.sm}` para botones, campos y bloques de código, `{rounded.md}` para peticiones y tablas. `{rounded.full}` solo en la insignia del contador. No hay diálogos.

## Components

Anatomía visual; el comportamiento está en [EXPERIENCE.md](EXPERIENCE.md#component-patterns). «Petición» es el nombre visible de la llamada retenida (ver EXPERIENCE.md).

- **Petición** (`fila-peticion`): herramienta en monoespaciada y servidor en tenue; meta (agente, enlace a la sesión, objetivo); argumentos en `bloque-codigo`; etiqueta de política y veredicto con su explicación. A la derecha, la cuenta atrás con «restante». Abajo, tras un borde, las acciones: Aprobar (`boton-principal`), Aprobar para toda la sesión (`boton-secundario`) y Rechazar (`boton-peligro`). El campo de motivo y la confirmación del permiso de sesión se abren bajo las acciones, en la misma fila, con `campo-texto` y los mismos botones.
  - **Urgente** (`fila-peticion-urgente`): cuenta atrás en `cuenta-atras-urgente`, con «⏱» y «Urgente».
  - **Resaltada** (`fila-peticion-resaltada`): borde de acento y la etiqueta «Desde el aviso».
  - **Resuelta** (`fila-peticion-resuelta`): sin acciones, texto en tenue y su estado. Sin opacidad.
- **Insignia de veredicto:** siempre icono y texto («✔ Encaja», «✖ No encaja», «? No disponible»), seguida de la explicación en `meta`.
- **Etiqueta de política:** «Política: permitir | bloquear | pedir aprobación», con borde y sin color de estado.
- **Etiqueta «En curso»** (Sesiones y Sesión): mismo estilo que `etiqueta-politica`, con borde y sin color de estado.
- **Selectores de política y clasificación:** control nativo con el estilo de `campo-texto`. A su lado, la marca «Propuesta» o «Manual» (`marca-politica`, sin color propio) y, tras guardar, «✔ Guardado» en `meta` y `{colors.encaja}`.
- **Línea de tiempo de la Sesión:** línea vertical en `{colors.borde}`. Cada llamada es un bloque `fila-peticion` sin acciones, con sus eventos como pares etiqueta/valor (Política, Veredicto, Decisión, Resultado). Argumentos y respuesta en `bloque-codigo` plegable. El error que recibió el agente lleva la marca «Error para el agente» en `{colors.no-encaja}`, y el que marcó el propio servidor (`isError`), «Error del servidor» con el mismo estilo. «Retenida por la política» o «Retenida por el supervisor» va en `meta` al principio de la Decisión, y la marca «Permiso de sesión», junto a la política, en `marca-politica`. Arriba, el resumen: una banda de `superficie` con pares etiqueta/valor.
- **Navegación:** `navegacion-elemento-activo`; la Bandeja lleva `insignia-contador`.
- **Indicador de conexión:** «● En vivo» (`indicador-en-vivo`) o «● Reconectando» (`indicador-reconectando`). La banda «Sin conexión en tiempo real» usa `{colors.no-disponible-fondo}`.
- **Estado de la llamada retenida:** icono y texto con los tokens `estado-*`.
- **Foco** (`foco`): contorno de 2 px en acento con 2 px de separación, también visible sobre el botón principal.
- **Tablas** (Servidores, Servidor, Sesiones) y **filas esqueleto**: `superficie`, separadores en `borde`, cabecera en `meta` y `texto-tenue`.

## Do's and Don'ts

| Hacer | No hacer |
| --- | --- |
| Reservar el color para veredicto, urgencia y estado | Usar el acento o los colores de estado como decoración |
| Acompañar todo color de estado con icono y texto | Distinguir veredicto o urgencia solo por el color |
| Monoespaciada para herramienta, argumentos y respuestas | Monoespaciada para la interfaz general |
| Interlineado mayor solo dentro de la petición | Aflojar la densidad del resto de la página |
| `borde-control` en el límite de los controles | Atenuar con opacidad o con el borde decorativo |
| Usar cada token con su pareja `-oscuro` | Texto blanco sobre el acento o el rojo en modo oscuro |
