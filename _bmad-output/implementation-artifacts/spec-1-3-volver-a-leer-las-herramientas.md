---
title: 'Historia 1.3: Volver a leer las herramientas'
type: 'feature'
created: '2026-12-31'
status: 'done'
baseline_commit: '39ace4bcd2ca16515ff6b384e99dbdbcd131f074'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-1-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Las herramientas de un servidor se leen solo en el alta. Si el servidor cambia, la pasarela sigue ofreciendo lo antiguo (FR-5).

**Approach:** Un botón en la pantalla Servidor pide la relectura al bff, y este a la gateway, que lee, compara y guarda en una sola transacción. Issue #11, tickets #12 y #13.

## Boundaries & Constraints

**Always:**
- Se compara por nombre exacto, según `docs/modelo-datos.md` → `tools`. `added` son las nuevas y las que reaparecen; `retired`, las ausentes que estaban activas; `changed`, las que seguían activas y cambian de clasificación derivada. Las tres listas van por nombre. Un cambio solo de descripción o de esquema se guarda y no va en ninguna.
- Todo o nada: con cualquier error no cambia ninguna fila, tampoco `tools_read_at`.
- Dos relecturas del mismo servidor van una detrás de otra: la segunda espera, conecta después de que acabe la primera y se compara con lo que esta dejó. Nunca se guarda una lista más antigua que la ya guardada.
- El bff lee el servidor y sus herramientas de una misma instantánea de la base, en `GET /api/servers/{id}`, en el `201` del alta y en la relectura.
- La credencial guardada se descifra solo en la gateway y solo para conectar. Si no hay, no se envía `Authorization`. No sale en logs, respuestas ni errores.
- Migración V006, solo permisos y por columnas: `hp_gateway` puede actualizar `servers.tools_read_at` y, en `tools`, `description`, `input_schema`, `annotations`, `derived_classification`, `is_active` y `retired_at`. No puede tocar nombres, URL, credencial ni `tool_settings`.

**Never:**
- Ni cambiar la política o la clasificación (épica 2), ni detectar cambios solos, ni avisar al agente (épica 3), ni comprobar el argumento `holdpoint_session` (épica 3).
- Ni códigos de error ni dependencias nuevos, ni «Última lectura» en la ficha.
- Ni cambios en `docs/entregas/` o en las pruebas congeladas, ni en `deferred-work.md`, salvo la entrada de abajo.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Sin credencial | `credential_encrypted` nulo | `200`; ninguna petición lleva `Authorization` | — |
| Con credencial | Servidor que exige el Bearer del alta | `200`; el Bearer llega al servidor y no sale en logs ni respuestas | — |
| Credencial que no se puede descifrar | Se guardó con otra `HP_GATEWAY_CREDENTIAL_KEY` | `422`, `code` 22, sin `reason`; no se conecta con el servidor y no cambia nada | «El servidor no aceptó la credencial. No se ha cambiado nada.»; el log de la gateway dice que no se pudo descifrar |
| Empieza a pedirla | Sin credencial guardada y el servidor da `401` | `422`, `code` 22, sin `reason` | «El servidor pide una credencial. No se ha cambiado nada.» |
| Solo cambia la descripción | Misma clasificación | Se guarda; las tres listas vacías y `tools_read_at` nuevo | — |
| Reaparece con otras anotaciones | Retirada y con ajustes | Mismo `id`, reclasificada, solo en `added` | — |
| Lista vacía | El servidor ya no ofrece nada | Se retiran todas | — |
| Datos que PostgreSQL no guarda, o lista mal formada | Como en el alta | `422`, `code` 3, `reason` 6; no cambia nada | — |
| Nombre repetido en la lista | Dos herramientas iguales | `409`, `code` 5; no cambia nada | — |
| Dos relecturas a la vez | La primera ya leyó la lista antigua y tarda; el servidor cambia | Las dos `200`; queda la lista nueva | — |
| Lectura durante una relectura | `GET /api/servers/{id}` mientras otra transacción cambia las dos tablas | `toolsReadAt` y `tools`, los dos de antes o los dos de después | — |
| No existe | `id` desconocido, o que no es un UUID en el bff | `404`, `code` 6; el panel pasa a «No existe este servidor» | — |
| Gateway caída | No responde o responde algo inesperado | `503`, `code` 20 | «No se pudo llegar a la pasarela. No se ha cambiado nada.» |
| Leyendo | Petición en curso | Botón desactivado; la tabla sigue visible | — |

**Decisiones (Francisco, 2026-12-31):**
- La V006 se crea como está descrita arriba.
- Una credencial que no se puede descifrar responde `422` con `code` 22, como si el servidor la rechazara.
- Al cerrar la historia se borra de `deferred-work.md` la entrada sobre las dos consultas del bff.
- La spec se mantiene entera, aunque pasa de 1.600 tokens.

</frozen-after-approval>

## Code Map

- `db/migrations/V003__servers_and_tools.sql` -- `hp_gateway` solo tiene `SELECT` e `INSERT`. Comprobado en un PostgreSQL 18 desechable: hoy `UPDATE` y `FOR NO KEY UPDATE` dan `42501`; con la V006, los dos funcionan y el resto de columnas sigue vetado.
- `src/Holdpoint.Gateway/Core/RegistrationService.cs` -- la comprobación de `declare_goal` y repetidos y la clasificación se comparten con la relectura; no se copian. El plazo de conexión es el mismo.
- `src/Holdpoint.Gateway/Adapters/ServerRepository.cs` -- patrón de la transacción y de la traducción de `23505` y de las clases 22 y 54. Las pruebas usan su constructor y `InsertAsync`: no cambian de firma.
- `src/Holdpoint.Gateway/Adapters/CredentialCipher.cs` -- solo cifra; falta `Decrypt`.
- `src/Holdpoint.Gateway/Adapters/McpProbe.cs` -- se reutiliza tal cual; admite credencial nula.
- `src/Holdpoint.Gateway/Program.cs` -- `Problem` recibe un `RegisterResult`; falta el `404`. `/internal/*` ya exige la clave.
- `db/queries/gateway/tools_active_names.sql` -- no excluye al propio servidor: la relectura necesita otra consulta.
- `src/Holdpoint.Bff/Data/ServerRepository.cs` -- `FindAsync` y `ListToolsAsync` abren una conexión cada uno. Solo los usa `ServersController.ReadAsync`, ninguna prueba.
- `src/Holdpoint.Bff/Services/GatewayClient.cs` -- envío, plazo y traducción que hay que compartir. El `404` solo se espera en la relectura.
- `src/Holdpoint.Bff/Controllers/ServersController.cs` -- `[RequireRoles(Role.Admin)]` cubre la clase; `Get` enseña a tratar el `id` mal formado. Sin cuerpo, no lleva `[RequireJsonBody]`; la cookie es `SameSite=Strict`.
- `src/panel/src/pages/Server/Server.tsx`, `i18n/errors.ts`, `i18n/es.json`, `api/client.ts` -- los textos de error de hoy terminan en «No se ha guardado nada.». `i18n.test.tsx` rechaza claves compuestas.
- `tests/*/SqlCatalogTests.cs` -- ningún literal de C# puede contener «update » ni «select », tampoco en un log.

## Tasks & Acceptance

**Execution:**
- [x] `db/migrations/V006__tools_refresh_grants.sql` -- los `GRANT UPDATE` por columnas (#12).
- [x] `db/queries/gateway/*.sql` -- bloquear y leer el servidor, listar sus herramientas, nombres activos en otros servidores, actualizar o reactivar, retirar y fijar `tools_read_at`; una por fichero (#12).
- [x] `src/Holdpoint.Gateway/Core/` -- comparación pura (`ToolComparison`) y servicio de relectura (#12).
- [x] `src/Holdpoint.Gateway/Adapters/{CredentialCipher,ServerRepository}.cs`, `Program.cs` -- descifrado, transacción y `POST /internal/servers/{id}/refresh` (#12).
- [x] `src/Holdpoint.Bff/Data/ServerRepository.cs` -- una sola lectura coherente que sustituye a las dos (#12).
- [x] `src/Holdpoint.Bff/{Services,Controllers,Presentation}/`, `docs/openapi.yaml` -- `POST /api/servers/{id}/refresh`; el contrato se regenera con `HP_UPDATE_OPENAPI=1` (#12).
- [x] `src/panel/src/` (`api/client.ts`, `i18n/`, `pages/Server/`) -- botón, resumen y errores (#13).
- [x] Pruebas, todas del autor de pruebas y en ficheros nuevos -- una por criterio (`AC1_…`) y una por fila de la matriz (`Matriz_…`). Con PostgreSQL, `Category=Integration`.

**Acceptance Criteria:**
- AC-1. Given un servidor que ahora ofrece una herramienta nueva, when se relee, then se inserta sin fila en `tool_settings`, sale en `server.tools` con su política propuesta (`policySource` 1) y va en `added`.
- AC-2. Given un servidor que ya no ofrece una herramienta, when se relee, then su fila se conserva con `is_active = false` y `retired_at`, va en `retired` y desaparece de la tabla del panel.
- AC-3. Given una herramienta retirada con fila en `tool_settings`, when reaparece, then su misma fila vuelve a estar activa, sin `retired_at` y con sus ajustes, y va en `added`.
- AC-4. Given una herramienta cuyas anotaciones cambian, when se relee, then se recalcula `derived_classification`, va en `changed` y `tool_settings` no cambia.
- AC-5. Given una lista con un nombre activo en otro servidor o con `declare_goal`, when se relee, then `409` con `code` 5 y no cambia nada, tampoco `tools_read_at`.
- AC-6. Given un servidor que no responde, o que rechaza la credencial o empieza a pedirla, when se relee, then `422` con `code` 2 y su `reason`, o con `code` 22 sin `reason`; no cambia nada, y el panel muestra el texto de relectura de EXPERIENCE.md, que termina en «No se ha cambiado nada.», y conserva la tabla.
- AC-7. Given una relectura correcta, when termina, then `tools_read_at` cambia en la misma transacción que las herramientas, y el panel resume solo las partes que no son cero («2 nuevas, 1 retirada», «1 cambiada») o dice «Sin cambios».
- AC-8. Given un Approver o un Auditor, when pide `POST /api/servers/{id}/refresh`, then recibe `403` con `code` 12 y la gateway no recibe nada.

## Implementation Notes

- Red: 43 casos nuevos en rojo. Green: 215 pruebas de .NET y 152 del panel, con los hashes de las pruebas sin cambios.
- `ServerRepository.LockForRefreshAsync` devuelve la relectura en curso, con la transacción abierta; descartarla sin guardar no cambia nada. `DeclaredTools` reúne la comprobación de nombres y la clasificación del alta y de la relectura.
- El `40P01` da `409` también en el alta, porque las dos comparten la traducción de errores.
- Los textos de error del panel llevan el final como parámetro: «No se ha guardado nada.» o «No se ha cambiado nada.».
- Tras la revisión: cuatro arreglos de código, `docs/api.md` (código 22) y nueve pruebas del autor (`Revision_…`). Dos nacieron en rojo y siete en verde, estas comprobadas con mutaciones. Suite final: 222 de .NET y 154 del panel.
- Queda un caso sin resolver: si el bff agota el plazo cuando la gateway ya confirma, el mensaje dice «No se ha cambiado nada.» aunque sí haya cambiado. El panel vuelve a pedir el servidor, así que la tabla es correcta.
- Durante el desarrollo fallaron de forma aislada algunas pruebas con Testcontainers, casi siempre por conexiones rechazadas; una, `ServerWithoutCredentialTests.C4_…`, sin causa conocida. Las dos suites completas de la comprobación final pasaron a la primera.
- Comprobación visual en Chromium con un bff simulado, en claro y oscuro. No se ha probado contra el compose ni se han ejecutado los humos, para no tocar el Holdpoint en marcha.

## Spec Change Log

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | ciega, casos límite (2) | Si el bff agota el plazo cuando la gateway ya confirma, el panel dice «No se ha cambiado nada.» y conserva la tabla antigua | medium | patch | `useRefreshServer` no hace nada en el error. El texto lo fija EXPERIENCE.md; volver a pedir el servidor y la lista corrige lo que se ve |
| 2 | ciega, casos límite | Si falla la lectura del bff después del `200` de la gateway, sale un `500` y se pierden las listas | medium | patch, con el 1 | El texto genérico no afirma que no haya cambios; el mismo arreglo actualiza la tabla |
| 3 | propia | `IsExpected` acepta el `404` también en el alta | low | patch | La spec solo lo espera en la relectura |
| 4 | ciega | El interbloqueo se responde como conflicto de nombres, sin rastro en el log | low | patch | El `409` lo fija la spec; falta una línea de log con el SQLSTATE |
| 5 | ciega | El alta escribe en el orden que declara el servidor y la relectura, por nombre: pueden cruzarse | low | patch | `InsertAsync` recorre `tools` sin ordenar; basta con ordenarlas |
| 6 | ciega | `docs/api.md` no dice que el código 22 cubre la credencial que no se puede descifrar | medium | patch | Decisión de Francisco del 2026-12-31 |
| 7 | verificación | Sin prueba de que una herramienta ya retirada no se retire otra vez | medium | patch (autor de pruebas) | Quitar `t.IsActive &&` no rompe ninguna prueba |
| 8 | verificación | Sin prueba de un nombre retirado en otro servidor | medium | patch (autor de pruebas) | Quitar `is_active AND` de la consulta no rompe ninguna prueba |
| 9 | verificación | Sin prueba de que se guardan `input_schema` y `annotations` | medium | patch (autor de pruebas) | Quitar esas líneas del `UPDATE` no rompe ninguna prueba |
| 10 | verificación | Sin prueba de que una relectura abandonada no cambia nada | medium | patch (autor de pruebas) | Ninguna prueba de la gateway cancela una petición |
| 11 | ciega, verificación | Sin prueba del interbloqueo (`40P01`) | medium | patch (autor de pruebas) | `RefreshRaceTests` solo produce `23505` |
| 12 | ciega, verificación | Sin prueba de que un `GET` anterior no pisa la relectura | medium | patch (autor de pruebas) | Quitar `cancelQueries` no rompe ninguna prueba |
| 13 | ciega | Sin prueba de que la credencial no sale cuando el servidor la rechaza | medium | patch (autor de pruebas) | AC-6 no mira la respuesta ni los logs |
| 14 | ciega, casos límite | Con tres relecturas a la vez y un servidor lento, la última agota los 30 s | low | rechazado | Se cancela sin cambiar nada, y AD-10 fija ese `503`; añadir un límite sería otro estado y otro código |
| 15 | casos límite | La espera del bloqueo puede superar los 30 s de Npgsql | low | rechazado | Solo si se configura un plazo de conexión de 30 s o más, por encima del que espera el bff |
| 16 | ciega, casos límite | Cada relectura ocupa una conexión mientras espera al servidor | low | rechazado | Solo la lanza un administrador, a mano; el límite del pool es 100 |
| 17 | casos límite | Reintentar tras un interbloqueo | low | rechazado | La spec fija `409`; exige dos servidores que se cruzan nombres a la vez |
| 18 | ciega | `server` puede ser posterior a las tres listas si otra relectura acaba en medio | low | rechazado | Es coherente en sí mismo y más reciente |
| 19 | ciega, casos límite | El resumen o el botón de un servidor pueden quedar mal al pasar a otro sin desmontar la página | false | — | Ningún enlace lleva de un servidor a otro: se pasa por la lista, que desmonta la pantalla |
| 20 | casos límite | Con la credencial que no se puede descifrar, el panel culpa al servidor | false | — | Es la decisión 1B de Francisco |
| 21 | ciega | Faltan pruebas directas de `Decrypt` | low | rechazado | El ciclo completo y la clave equivocada ya se prueban con la gateway |
| 22 | ciega | Sin aviso accesible mientras espera | low | rechazado | La spec fija el mismo texto y el botón desactivado, como en el alta |
| 23 | ciega | Un `400` de la gateway en la relectura no deja log | low | rechazado | La relectura no lleva cuerpo y la gateway no responde `400` |
| 24 | ciega | `InsertOutcome.Created` y los dos booleanos de `errorText` | low | rechazado | El enumerado lo usan pruebas congeladas; `errorText` se llama en pocos sitios |
| 25 | ciega | Sin prueba de la lista de Servidores, del resumen anterior ni del cambio de servidor | low | rechazado | Lo primero no se distingue en pantalla (se vuelve a pedir al abrirla); lo último, ver 19 |
| 26 | ciega | `deferred-work.md` conserva la entrada | false | — | Se borra al cerrar la historia, como está decidido |
| 27 | secretos | Dos tokens literales en `RefreshTests` | low | rechazado | Son inventados, siguen la regla `prueba-` de AD-24 y la prueba está congelada |

## Design Notes

- **Contratos.** Los de `docs/api.md`: gateway `200 { added, retired, changed }`; bff `200 { added, retired, changed, server }`.
- **Bloqueo.** La transacción empieza con `SELECT … FOR NO KEY UPDATE` sobre la fila del servidor, antes de conectar, y dura lo que tarda el servidor (10 s como máximo). No frena las lecturas ni el alta, y vale con varias réplicas. Dos relecturas seguidas caben en los 30 s que espera el bff; si no, cancela y no cambia nada.
- **Orden de escritura.** Primero se retira y luego se inserta o reactiva, siempre por nombre. Una carrera entre servidores por el mismo nombre (`23505` o `40P01`) da `409`.
- **Comparación pura**, para su prueba unitaria sin E/S, en `Holdpoint.Gateway.Core`: `ToolComparison.Compare(IReadOnlyList<StoredTool> stored, IReadOnlyList<NewTool> declared)`, con `StoredTool(Guid Id, string Name, short DerivedClassification, bool IsActive)`. Devuelve un objeto con `Added`, `Retired` y `Changed` (listas de nombres).
- **Lectura coherente.** Transacción `REPEATABLE READ` de solo lectura con las dos consultas de hoy. Prueba sin azar: una sesión toma `LOCK TABLE tools IN ACCESS EXCLUSIVE MODE`, se lanza el `GET`, se espera a verlo bloqueado en `pg_stat_activity`, y la sesión cambia las dos tablas y confirma.
- **Panel.** Botón secundario «Volver a leer herramientas» a la derecha del nombre, solo con el servidor cargado, y con el mismo texto mientras espera. El resumen va en `role="status"` y el error en `ErrorState`; los dos se quitan al volver a pulsar. Con éxito, la respuesta sustituye al servidor en caché, sin que la pise un `GET` anterior, y la lista de Servidores se invalida.

## Verification

**Commands:**
- `dotnet test` -- todo en verde, con Testcontainers.
- `cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook` -- sin errores.

**Manual checks:**
- La pantalla en un navegador con un bff simulado, en claro y oscuro, sin tocar los contenedores `holdpoint-*`.
