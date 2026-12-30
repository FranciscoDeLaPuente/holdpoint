---
title: 'Alta de servidor en un diálogo sobre la lista'
type: 'feature'
created: '2026-12-30'
status: 'done'
route: 'dispatch'
---

# Alta de servidor en un diálogo (Issue #94)

Cambio aprobado por Francisco el 2026-12-30: `_bmad-output/planning-artifacts/sprint-change-proposal-2026-12-30.md`.

## Comportamiento

- **D-1.** En `/servers/new` se ve la lista de Servidores (`h1` «Servidores») y, encima, un diálogo modal cuyo nombre accesible es «Alta de servidor», con el formulario actual. El título de la pestaña es «Alta de servidor · Holdpoint»; al cerrar, «Servidores · Holdpoint».
- **D-2.** «Registrar servidor», en la cabecera o en el estado vacío, lo abre. Un enlace directo a `/servers/new` también.
- **D-3.** Al abrir, el foco va a «Nombre». Al cerrarlo sin registrar, a «Registrar servidor», también si se entró por enlace directo.
- **D-4.** «Cancelar», `Esc` y «Atrás» lo cierran y dejan `/servers`, sin guardar ni pedir de nuevo el alta. Al volver a abrirlo, los campos están vacíos.
- **D-5.** Un clic en el fondo no lo cierra ni borra lo escrito.
- **D-6.** Mientras conecta, «Cancelar», `Esc` y «Atrás» no lo cierran: abren «¿Salir del alta?» encima. `Esc` ahí cierra solo la confirmación. El resto de la confirmación no cambia.
- **D-7.** Si el navegador cierra el diálogo sin dejar cancelarlo (segundo `Esc` seguido), cuenta como cancelar: sin nada en curso, se va a `/servers`; mientras conecta, el alta sigue abierta y modal, con la confirmación encima. Nunca queda `/servers/new` sin diálogo.
- **D-8.** El alta correcta lleva a `/servers/{id}`; «Atrás» desde ahí vuelve a `/servers`, sin el diálogo.
- **D-9.** Un fallo al cargar la lista de debajo no impide registrar.
- **D-10.** Sin el rol de administrador, `/servers/new` sigue mostrando «Sin permiso», sin diálogo ni peticiones.
- **D-11.** Al cerrar el alta sin registrar (por cualquier camino, también al interrumpir), la lista se vuelve a pedir sin dejar de verse: el servidor puede existir ya, porque lo creó otra persona o porque la interrupción llegó tarde.
- **D-12.** Si la lista llega vacía después de cerrar el alta, el foco sigue en «Registrar servidor», aunque el botón cambie de sitio. Si para entonces el foco está en otro control, no se mueve.

Los errores, las validaciones, los límites y el tratamiento de la credencial no cambian.

## Fuera

- Convertir otras pantallas en diálogos.
- Conservar lo escrito al cerrar.

## Pruebas

- Cambios aprobados en pruebas congeladas: la tabla de la propuesta (§4), y nada más.
- Comportamiento nuevo: `src/panel/src/servers.dialog.test.tsx` y, tras la revisión, `src/panel/src/servers.dialog.review.test.tsx`.

## Código

- `ui/FormDialog/`: primitivo nuevo sobre `<dialog>` nativo, con título, contenido y `onCancel`, y su historia de Storybook. Comparte el aspecto con `ConfirmDialog`.
- `routes.tsx`: `new` es hija de `/servers`; `Servers` pinta la hija encima.
- `pages/ServerNew`, `pages/Servers`, y `ServerForm.module.css` si sobra la caja dentro del diálogo.

## Revisión

Revisor independiente, con ejecución en Chromium (2026-12-30):

| Hallazgo | Gravedad | Decisión |
| --- | --- | --- |
| La lista no se recargaba al cerrar el alta sin registrar | Media | Corregido (D-11) |
| Si la lista llegaba vacía tras cerrar, el foco se perdía | Baja | Corregido (D-12) |
| Faltaban pruebas de «Atrás» tras cancelar y de StrictMode | Baja | Añadidas |
| Tras abrir y cancelar, el primer «Atrás» se queda en `/servers`: hay dos entradas seguidas en el historial | Baja | Aceptado: sustituir la entrada evita que «Atrás» reabra el alta |

Comprobado: 115 pruebas del panel, lint, compilación, Storybook y el recorrido en Chromium con la API simulada. Sin comprobar: Firefox, Safari y un lector de pantalla.
