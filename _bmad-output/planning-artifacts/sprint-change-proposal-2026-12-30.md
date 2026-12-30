---
titulo: "Propuesta de cambio: el alta de servidor, en un diálogo"
fecha: 2026-12-30
autor: "Francisco de la Puente (con bmad-correct-course)"
modo: batch
alcance: Minor
estado: aprobada (2026-12-30)
---

# Propuesta de cambio: el alta de servidor, en un diálogo

## 1. Resumen del problema

Al probar en local la historia 1.1, Francisco pidió que el alta de servidor sea un diálogo sobre la lista de Servidores, y no una pantalla completa. Es un formulario de tres campos y así no se pierde de vista la lista (Issue #94).

## 2. Análisis de impacto

| Elemento | Impacto |
| --- | --- |
| Épicas e historias | Épica 1, historia 1.1. Los criterios de aceptación no cambian. Se hace antes de la 1.2 |
| PRD y arquitectura | Ninguno: ni alcance, ni API, ni capas |
| UX | `EXPERIENCE.md`: tabla de pantallas, estados del alta, diálogos del MVP y título de la pestaña. `DESIGN.md`: componente de diálogo con formulario. Maquetas `key-servers.html` y `key-servers-oscuro.html` |
| README | Texto y captura del alta |
| Panel | `ServerNew`, `Servers`, `routes.tsx` y un primitivo de diálogo en `ui/`, con su historia de Storybook |
| Pruebas congeladas | Cinco pruebas y dos ayudantes (§4) |

## 3. Enfoque recomendado

**Ajuste directo.** Comportamiento:

- «Registrar servidor» abre el diálogo «Alta de servidor» sobre la lista. La ruta sigue siendo `/servers/new`: «Atrás» lo cierra y un enlace directo abre la lista con el diálogo encima.
- «Cancelar» o `Esc` lo cierran sin guardar. Un clic fuera no hace nada.
- El foco empieza en «Nombre» y, al cerrar, vuelve a «Registrar servidor».
- Mientras conecta, cerrarlo abre «¿Salir del alta?» encima. `Esc` actúa solo sobre el diálogo de encima.
- El `h1` es «Servidores»; el título de la pestaña sigue siendo «Alta de servidor · Holdpoint».
- El alta correcta lleva a la ficha, como ahora.

**Consecuencia:** es un diálogo modal, así que mientras está abierto no se puede pulsar la navegación. Para ir a otra pantalla o salir de la sesión hay que cerrarlo antes, o usar «Atrás».

**Riesgo:** bajo. Lo más delicado es el foco y `Esc` con dos diálogos; se comprueba también en un navegador real.

## 4. Cambios en las pruebas congeladas

Sacados de un prototipo desechable: sin tocar las pruebas fallan 5 de 84; con estos cambios pasan las 84.

| Fichero | Prueba o ayudante | Cambio | Motivo |
| --- | --- | --- | --- |
| `servers.review.test.tsx` | `…un_unico_h1_y_su_titulo_de_pestana` | En `/servers/new`, el `h1` esperado es «Servidores» | La lista queda debajo |
| `servers.review.test.tsx` | `…error_llegado_con_el_dialogo_abierto…` | Busca el diálogo por su nombre, «¿Salir del alta?» | Hay dos diálogos |
| `servers.matrix.test.tsx` | `…seguir_esperando_o_esc…` | Lo mismo | Hay dos diálogos |
| `servers.matrix.test.tsx` | `…respuesta_con_el_dialogo_abierto…` | Lo mismo, dos veces | Hay dos diálogos |
| `servers.matrix.test.tsx` | `…ir_a_login_mientras_conecta…` | En vez de «no se abre ningún diálogo», «no se abre la confirmación» | El alta ya es un diálogo |
| `servers.test.tsx` | `AC23_…abre_el_dialogo_modal` | `showModal` se llama dos veces, no «alguna vez» | No falla, pero dejaría de comprobar la confirmación |
| `test/servers.ts` | `openDialog()` | Devuelve la confirmación, no cualquier diálogo | Lo usan las anteriores |
| `test/setup.ts` | Imitación de `showModal()` | `Esc` solo llega al diálogo de encima | Es lo que hace el navegador |

Las pruebas del comportamiento nuevo van en un fichero nuevo.

## 5. Traspaso

Alcance menor: implementación directa con TDD y revisión, en `task/94-alta-en-un-dialogo`.
