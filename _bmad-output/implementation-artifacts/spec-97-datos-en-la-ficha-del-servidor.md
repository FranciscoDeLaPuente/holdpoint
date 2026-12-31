---
title: 'Número de herramientas y última lectura en la ficha del servidor'
type: 'feature'
created: '2026-12-31'
status: 'done'
baseline_commit: 'b61812ebbb38753f95a1e1efed34d2b5140923eb'
route: 'dispatch'
---

# Datos en la ficha del servidor (Issue #97)

Cambio de UX pedido por Francisco el 2026-12-31, después de la historia 1.3. La maqueta (`key-server.html`) ya lo mostraba; las specs de la 1.2 y la 1.3 lo dejaron fuera porque EXPERIENCE.md no lo pedía.

## Comportamiento

- **F-1.** En `/servers/{id}`, bajo el nombre y en este orden: la URL, el número de herramientas activas, «Última lectura: {fecha}» y «Credencial guardada» o «Sin credencial».
- **F-2.** El número concuerda: «0 herramientas», «1 herramienta», «5 herramientas». Es la longitud de `tools`, que solo trae las activas.
- **F-3.** La fecha es `toolsReadAt`, con el mismo formato que en la lista de Servidores.
- **F-4.** Tras una relectura correcta, los dos datos son los de la respuesta. Si la relectura falla y el servidor no ha cambiado, siguen igual.

## Fuera

- Cambios en la gateway, el bff, la base de datos o la API.
- Cambios en la lista de Servidores o en pruebas que ya existen.

## Pruebas

Una por punto (`F1_…` a `F4_…`), del autor de pruebas, en `src/panel/src/server.meta.test.tsx`.

## Código

- `src/panel/src/pages/Server/Server.tsx` -- los datos van en el párrafo `styles.meta`.
- `src/panel/src/i18n/es.json` -- textos nuevos, con claves literales en `t()`. `i18n/format.ts` → `formatDateTime` se reutiliza.

## Comprobación

`cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook`

## Resultado (2026-12-31)

- Panel: 158 de 158 pruebas en verde; lint, build y Storybook sin errores. Las cuatro pruebas nuevas nacieron en rojo y no han cambiado desde entonces.
- Capturas con el bff simulado, en claro y en oscuro: los cuatro datos caben en una línea a 1100 px.
- Revisión independiente del diff: sin hallazgos.
- No se ha ejecutado `dotnet test`: el cambio no toca .NET.
