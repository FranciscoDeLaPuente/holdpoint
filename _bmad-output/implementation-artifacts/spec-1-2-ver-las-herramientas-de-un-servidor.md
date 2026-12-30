---
title: 'Historia 1.2: Ver las herramientas de un servidor'
type: 'feature'
created: '2026-12-30'
status: 'done'
baseline_commit: 'b288445b6acfda05552fb785adea7966855a0626'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-1-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/DESIGN.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `/servers/{id}` es una página vacía y el bff no tiene `GET /api/servers/{id}`: el administrador no ve qué riesgo declara cada herramienta ni qué le pasará al agente (FR-4, FR-7).

**Approach:** La tabla `tool_settings` (vacía), la lectura de un servidor con la clasificación y la política efectivas, y la pantalla Servidor de solo lectura. Issue #7, tickets #8, #9 y #10.

## Boundaries & Constraints

**Always:**
- Clasificación efectiva = `classification_override ?? derived_classification`. Política efectiva = `policy_override ?? ProposedPolicy.For(clasificación efectiva)`. El origen es `Manual` solo si hay valor manual. Se calcula en `ServerTransformer`, que es puro, con los datos de una sola consulta. Vale también para el `201` del alta.
- `tool_settings` la escribe `hp_bff` (`SELECT`, `INSERT`, `UPDATE`); `hp_gateway` solo la lee.
- Capas de AD-23, textos con `t()` y clave literal, CSS solo con tokens semánticos, y documentación en español de todo lo público.

**Never:**
- Ni selectores ni `PUT` (épica 2), ni «Volver a leer herramientas» (1.3), ni cambios en la gateway, ni dependencias nuevas.
- Ni el número de herramientas ni «Última lectura» en la ficha: salen en la maqueta, pero ni EXPERIENCE.md ni el ticket los piden.
- Ni cambios en `docs/entregas/` o `deferred-work.md`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Solo clasificación manual | `delete_task` con `classification_override` 2 | `classification` 2 `Manual`; `policy` 1 `Proposed` | — |
| Solo política manual | `list_tasks` con `policy_override` 2 | `classification` 1 `Derived`; `policy` 2 `Manual` | — |
| `id` que no es un UUID | `GET /api/servers/x` | `404` con `code` 6, como uno que no existe | — |
| Herramienta sin descripción | `description: null` | Celda vacía | — |
| Cargando | Petición pendiente | `Skeleton`, `role="status"` «Cargando» | — |
| Error al cargar | 500, red caída, o un 200 sin lista `tools` | «No se pudo completar. Inténtalo de nuevo.» y «Reintentar», que vuelve a pedirlo | La navegación sigue disponible |
| Servidor sin herramientas | `tools: []` | «Este servidor no ofrece herramientas.» en lugar de la tabla | — |

**Decisiones (Francisco, 2026-12-30):**
- Cambios aprobados en pruebas congeladas, y ninguno más: `TRUNCATE tools, servers CASCADE` en `ServerIntegrationTests.ResetAsync` (bff) y en `ResetAsync` de `Support.cs` (gateway), porque `tool_settings` referencia a `tools`. Los hace el autor de pruebas.
- Un servidor sin herramientas muestra «Este servidor no ofrece herramientas.»; el texto se añade a EXPERIENCE.md.
- La spec se mantiene entera, aunque pasa de 1.600 tokens.

</frozen-after-approval>

## Code Map

- `db/migrations/V003__servers_and_tools.sql` -- modelo de estilo, nombres de restricciones y `GRANT`. La nueva es la V005.
- `docs/modelo-datos.md` → `tool_settings` -- columnas y reglas; no cambia.
- `db/queries/bff/tools_list_by_server.sql` -- se amplía con `LEFT JOIN tool_settings`; sigue ordenando por nombre y filtrando `is_active`. No hace falta una consulta nueva.
- `src/Holdpoint.Bff/Data/ServerRepository.cs` -- `ToolRow` gana los dos valores manuales (`short?`); `FindAsync` y `ListToolsAsync` se reutilizan.
- `src/Holdpoint.Bff/Transformers/ServerTransformer.cs` -- `ToToolDto` fija hoy `Derived` y `Proposed`.
- `src/Holdpoint.Bff/Controllers/ServersController.cs` -- `[RequireRoles(Role.Admin)]` ya cubre la clase. Sin `[ApiController]`, un `Guid` mal formado deja `ModelState` inválido; con `{id:guid}` el `404` saldría sin cuerpo.
- `src/Holdpoint.Bff/Presentation/ProblemFactory.cs` -- falta el `404`. `ErrorCode.ServerNotFound` ya existe.
- `src/Holdpoint.Domain/ProposedPolicy.cs` -- existe desde la 1.1; no cambia.
- `docs/openapi.yaml` -- se regenera con `HP_UPDATE_OPENAPI=1`. `docs/openapi-objetivo.yaml` no incluye este endpoint y no cambia.
- `src/panel/src/pages/Servers/Servers.tsx` -- patrón de carga, error y `networkMode: 'always'`.
- `src/panel/src/components/ServerTable/` -- patrón de tabla, estilos e historia.
- `src/panel/src/pages/Forbidden/Forbidden.tsx` -- enlace «Ir a {screen}», para «No existe este servidor».
- `src/panel/src/api/client.ts`, `domain/enums.ts` (generado, no se edita), `i18n/es.json` -- `i18n.test.tsx` rechaza las claves compuestas.
- `servers.review.test.tsx` y `navigation.matrix.test.tsx` -- abren `/servers/{id}` con respuestas que no son un servidor: el `h1` tiene que seguir siendo «Servidor» y la página no puede romperse.

## Tasks & Acceptance

**Execution:**
- [x] `db/migrations/V005__tool_settings.sql` -- tabla, `CHECK` de rango y permisos (#8).
- [x] `db/queries/bff/tools_list_by_server.sql`, `Data/ServerRepository.cs`, `Transformers/ServerTransformer.cs` -- clasificación y política efectivas (#9).
- [x] `Controllers/ServersController.cs`, `Presentation/ProblemFactory.cs`, `docs/openapi.yaml` -- `GET /api/servers/{id}` y su `404` (#9).
- [x] `src/panel/src/api/client.ts`, `i18n/es.json` -- tipos `Server` y `Tool`, `api.server(id)`, que falla si no hay lista `tools`, y textos (#10).
- [x] `src/panel/src/components/{ToolTable,PolicyMark}/`, `pages/Server/` -- pantalla e historias (#10).
- [x] `EXPERIENCE.md` → State Patterns -- estado vacío de Servidor.
- [x] Pruebas, todas del autor de pruebas y en ficheros nuevos -- una por criterio (`AC2_…`; AC-1 no, ya la tiene) y una por fila de la matriz (`Matriz_…`), más los dos `CASCADE` aprobados. Las que usan PostgreSQL llevan `Category=Integration`.

**Acceptance Criteria:**
- AC-1. Given cada clasificación, when `ProposedPolicy.For` la evalúa, then solo lectura y normal → permitir; destructiva y sin anotar → pedir aprobación. (Ya la cubre `ProposedPolicyTests.AC1c…`, en verde desde la 1.1: no se escribe otra.)
- AC-2. Given un servidor con herramientas activas, una retirada y sin ajustes, when un Admin pide `GET /api/servers/{id}`, then recibe `200 Server` con `hasCredential`, sin la credencial, y solo las activas, por nombre, con `description`, `classification`, `classificationSource` 1, su política propuesta y `policySource` 1.
- AC-3. Given el servidor de ejemplo, when un Admin abre `/servers/{id}`, then ve el nombre, la URL, «Credencial guardada» y, en la fila de cada herramienta, su descripción y: `list_tasks` «solo lectura», «permitir», «Propuesta»; `delete_task` «destructiva», «pedir aprobación», «Propuesta»; `edit_task` «sin anotar», «pedir aprobación», «Propuesta». Con `hasCredential: false`, «Sin credencial».
- AC-4a. Given un `id` que no existe, when un Admin lo pide, then la API responde `404` `application/problem+json` con `code` 6 y `codeDesc` `server_not_found`.
- AC-4b. Given ese `404`, when se abre `/servers/{id}`, then el panel muestra «No existe este servidor» con un enlace a `/servers`, sin «Reintentar».
- AC-5. Given un Approver o un Auditor, when pide `GET /api/servers/{id}`, then recibe `403` con `code` 12.
- AC-6. Given la base migrada, when se escribe en `tool_settings`, then `hp_bff` puede insertar y actualizar pero no borrar; `hp_gateway` puede leer pero no escribir; y los `CHECK` rechazan `classification_override` 0 y 5 y `policy_override` 0 y 4.
- AC-7. Given las historias de Storybook, when se pintan, then existen, en claro y oscuro, `ToolTable` `Default` y `PolicyMark` `Proposed` y `Manual`.

## Implementation Notes

- Red: 16 casos nuevos en rojo. Green: 177 pruebas de .NET y 143 del panel, con los hashes de las pruebas sin cambios.
- El estilo común de las tablas pasa a `ui/table.module.css`, que usan `ServerTable` y `ToolTable`, y se añade el token `--tam-herramienta` (DESIGN.md).
- Tras la revisión: cinco arreglos pequeños y cuatro pruebas nuevas del autor (`Revision_…`), que nacieron en verde y se comprobaron con mutaciones. Suite final: 179 de .NET y 145 del panel.
- Comprobación visual en Chromium 1248 con un bff simulado: servidor con herramientas, sin ellas y que no existe, en claro y oscuro. No se ha probado contra el compose, para no tocar el Holdpoint en marcha.

## Spec Change Log

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | ciega | El enlace «Ir a Servidores» sale con el azul del navegador, ilegible en oscuro | medium | patch | Ningún CSS del panel da estilo a `a` ni fija `color-scheme`. En `Forbidden` ya pasaba |
| 2 | ciega, casos límite | Una descripción larga sin espacios ensancha la tabla y saca de la vista la clasificación y la política | medium | patch | La celda no lleva `overflow-wrap`; el texto lo pone un servidor externo |
| 3 | ciega, casos límite | Se pierden los saltos de línea de la descripción | low | patch | Frecuentes en MCP; se arregla con una declaración de CSS |
| 4 | casos límite | Un número de clasificación o política desconocido deja la celda en blanco | low | rechazado | El panel y el bff se despliegan juntos, con los enumerados generados de `Domain` y `CHECK` en la base |
| 5 | ciega | No se ve si la clasificación es manual | low | rechazado | EXPERIENCE.md solo pide la marca en la política, y corregir la clasificación (FR-8) está recortado |
| 6 | ciega, verificación | Ninguna prueba comprueba «Manual», «normal» y «bloquear» | medium | patch (autor de pruebas) | Cambiar esos textos no rompe ninguna prueba |
| 7 | ciega | Sin prueba con los dos valores manuales a la vez | medium | patch (autor de pruebas) | La matriz solo los prueba por separado |
| 8 | ciega | El servidor y sus herramientas se leen en dos consultas | false | — | Hoy ningún código actualiza `servers` ni `tools`: no hay lectura mezclada posible. A tener en cuenta en la 1.3 |
| 9 | ciega | `updated_at` no se actualiza sola en un `UPDATE` | false | — | Aún no hay quien escriba; lo hará el `PUT` de la épica 2, como el resto de fechas del esquema |
| 10 | ciega | La tabla admite una fila sin ningún valor manual | low | rechazado | `docs/modelo-datos.md` no define ese `CHECK`, y el resultado sería el mismo que sin fila |
| 11 | ciega | AC-6 no prueba los límites válidos de los `CHECK` | medium | patch (autor de pruebas) | Un rango más estrecho por error pasaría |
| 12 | ciega | El contrato no dice que un `id` mal formado da `404` | low | patch | Basta una frase en `EndpointDescription` |
| 13 | ciega | Resumen de `ListToolsAsync` desfasado; también el de `ResetAsync` en `Support.cs` | low | patch, solo el primero | El segundo está en una prueba congelada, y el cambio aprobado es solo el `CASCADE` |
| 14 | ciega | `sprint-status.yaml` sigue en `in-progress`; `h1` y `h2` con el mismo tamaño | low | rechazado | El estado se actualiza al cerrar la revisión; DESIGN.md no define otro tamaño de título |
| 15 | verificación | Sin prueba de que un refresco fallido conserva el servidor cargado | medium | patch (autor de pruebas) | Invertir las dos ramas no rompe ninguna prueba; en la lista sí la hay |
| 16 | secretos | Sin hallazgos | — | — | — |
| 17 | propia, en el navegador | Con una descripción larga, los nombres de herramienta se parten («archive_t/ask») | medium | patch | Captura a 1100 px, antes y después |

## Design Notes

- `h1` y título de la pestaña, «Servidor» (EXPERIENCE.md, que manda sobre la maqueta); el nombre va debajo, como `h2`.
- Columnas: «Herramienta», «Descripción», «Clasificación» y «Política». Los demás valores son «normal», «bloquear» y «Manual». La marca va junto a la política, con el estilo `marca-politica`.

## Verification

**Commands:**
- `dotnet test` -- todo en verde, con Testcontainers.
- `cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook` -- sin errores.

**Manual checks:**
- La pantalla en un navegador, en claro y oscuro, sin tocar los contenedores `holdpoint-*`.
