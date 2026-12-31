---
title: 'Resultado de la relectura en un diálogo'
type: 'feature'
created: '2026-12-31'
status: 'done'
baseline_commit: '90fd01cbbe7017dd99ff23aa5822293178354abc'
route: 'dispatch'
---

# Resultado de la relectura en un diálogo (Issue #98)

Cambio de UX pedido por Francisco el 2026-12-31, después de la historia 1.3. Decidió que el resultado salga en un diálogo con «Cerrar» y que los errores sigan en la página.

## Comportamiento

- **D-1.** Tras una relectura correcta se abre un diálogo modal con el título «Herramientas leídas» (su nombre accesible), el resumen de siempre («2 nuevas, 1 retirada» o «Sin cambios») y el botón «Cerrar», que recibe el foco. El resumen sale solo ahí: la línea de la ficha desaparece.
- **D-2.** «Cerrar» y `Esc` lo cierran. El foco vuelve al botón «Volver a leer herramientas» y el resumen deja de estar en la página. Un clic fuera no lo cierra.
- **D-3.** Si la relectura falla, no se abre ningún diálogo: el error sale en la página, como hasta ahora.
- **D-4.** Una vez cerrado, otra relectura correcta vuelve a abrirlo con su propio resumen, aunque sea el mismo texto.

## Fuera

- Enumerar en el diálogo los nombres de las herramientas.
- Cambios en la gateway, el bff, la base de datos o la API, y en pruebas que ya existen.

## Pruebas

Una por punto (`D1_…` a `D4_…`), del autor de pruebas, en `src/panel/src/server.refresh.dialog.test.tsx`.

## Código

- `src/panel/src/ui/MessageDialog/` -- diálogo nuevo con un mensaje y un botón, sobre `<dialog>` nativo y `dialog.module.css`, con su historia de Storybook.
- `src/panel/src/pages/Server/` -- `Server.tsx` lo abre con el resultado y `useRefreshServer.ts` permite descartarlo.
- `src/panel/src/i18n/es.json` -- textos `refresh.done` y `refresh.close`.
- `EXPERIENCE.md` y `DESIGN.md` -- el diálogo nuevo.

## Comprobación

`cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook`

## Resultado (2026-12-31)

- Panel: 162 de 162 pruebas en verde; lint, build y Storybook sin errores. D1, D2 y D4 nacieron en rojo; D3 ya pasaba y queda como protección. Ninguna prueba anterior ha cambiado.
- Chrome real con el bff simulado, en claro y en oscuro: foco en «Cerrar», cierre con «Cerrar» y `Esc`, foco de vuelta en el botón, un clic fuera no lo cierra y un error no lo abre.
- Revisión independiente del diff: sin hallazgos. Caso raro anotado y no corregido, deducido del código: si se salta en el historial a otro servidor con el diálogo abierto y se vuelve igual, puede reaparecer; la línea anterior hacía lo mismo.
- No se ha ejecutado `dotnet test`: el cambio no toca .NET.
