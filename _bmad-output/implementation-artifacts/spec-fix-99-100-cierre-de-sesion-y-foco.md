---
title: 'Cierre de la sesión MCP dentro del plazo y foco tras un fallo al releer'
type: 'bugfix'
created: '2026-12-31'
status: 'done'
baseline_commit: '3686932ef3a41b09bd1a9c05f178e8ed0b524420'
route: 'dispatch'
---

# Fallos de la revisión de la épica 1 (Issues #99 y #100)

## #99. El cierre de la sesión MCP no respeta el plazo

Al cerrar la sesión, el SDK envía un `DELETE` que no recibe ni el plazo de la sonda ni la cancelación de quien llama. Si el servidor no lo contesta, la sonda espera los 100 s de `HttpClient`.

- El plazo único de la sonda (AD-10) cubre también el cierre, y la cancelación de quien llama lo corta.
- Si las herramientas se han leído bien, un cierre sin respuesta no las descarta.
- La sesión se sigue cerrando: el `DELETE` se envía igual.

## #100. El foco se pierde si falla la relectura

- Al salir el error, el foco vuelve a «Volver a leer herramientas» si se había perdido al desactivarse el botón.
- Si la persona ya lo ha puesto en otro control, se queda ahí.

## Fuera

- La cifra «10 s» del texto del tiempo agotado: es el literal de EXPERIENCE.md y el plazo por defecto.

## Pruebas

Del autor de pruebas: `tests/Holdpoint.Gateway.Tests/ProbeSessionCloseTests.cs` y `src/panel/src/server.refresh.focus.test.tsx`.

## Resultado (2026-12-31)

- `McpProbe` usa un `HttpClient` propio cuyas peticiones siguen el plazo de la sonda. Si el plazo ya ha vencido al cerrar, el `DELETE` no llega a salir y la sesión queda para que la caduque el servidor.
- Un servidor que lista bien pero no contesta al cierre se registra igual, pero la respuesta tarda el plazo entero (10 s por defecto).
- `Server.tsx` devuelve el foco al botón cuando sale el error, si el foco estaba en la página. Comprobado en Chrome con una respuesta lenta: antes se perdía y ahora vuelve.
- 226 pruebas de .NET y 166 del panel en verde; lint y build sin errores. Ninguna prueba anterior ha cambiado.
- Sin segunda revisión independiente: los dos fallos vienen de la revisión de la épica y los arreglos son pequeños.
