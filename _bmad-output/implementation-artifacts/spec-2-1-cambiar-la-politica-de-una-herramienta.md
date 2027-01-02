---
title: 'Historia 2.1: Cambiar la política de una herramienta'
type: 'feature'
created: '2026-12-31'
status: 'done'
baseline_commit: '9c19905bcb3864363cdd27a331642e624d8e5450'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-2-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La ficha del servidor muestra la política de cada herramienta, pero el administrador no puede cambiarla (FR-6).

**Approach:** `PUT /api/tools/{id}/policy` en el bff y un selector por herramienta en la pantalla Servidor, que guarda al cambiarlo. Issue #34, tickets #35 y #36.

## Boundaries & Constraints

**Always:**
- Guardar la política escribe solo `policy_override`, `updated_by` (el `displayName` de la sesión) y `updated_at`. Nunca `classification_override`.
- Comprobar que la herramienta está activa, guardar y leer la respuesta es una sola sentencia SQL. Entre dos administradores vale el último cambio.
- El cuerpo se valida antes que el `id`: un cuerpo inválido da `400` aunque la herramienta no exista.
- El selector no se desactiva nunca: ni al guardar ni durante una relectura. Así no pierde el foco.
- Los cambios de una misma herramienta se envían de uno en uno, en orden. Los de herramientas distintas, en paralelo.
- Una respuesta antigua no pisa un dato más nuevo (ver la matriz).
- Los componentes de `components/` no piden datos (AD-23): las peticiones son de la página.

**Never:**
- Ni clasificación (2.2), ni efecto en el agente (épica 3), ni opción para volver a «Propuesta».
- Ni migraciones, dependencias, códigos de error o avisos emergentes nuevos.
- Ni cambios en `docs/entregas/`, en `deferred-work.md` o en pruebas congeladas, salvo los aprobados abajo.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Ya tenía ajustes | Fila con `classification_override` 2 | Se actualiza la fila; la clasificación sigue en 2, `Manual` | — |
| Misma política que la propuesta | `PUT` con el valor propuesto | `200`, `policySource` `Manual` | — |
| Cuerpo no válido | `policy` 0, 4, 1.5, `"1"` o `"Block"`; sin cuerpo; cuerpo `null`; otro `Content-Type` | No se guarda nada | `400`, `code` 19 |
| `id` desconocido o que no es un UUID | Cuerpo válido | No se crea ninguna fila | `404`, `code` 7 |
| Se retira justo al guardar | Una relectura sin confirmar la retira | `200`: el guardado cuenta como anterior a la retirada, no espera, y el ajuste se conserva por si reaparece | Si la retirada ya está confirmada, `404`, `code` 7 |
| Dos selectores seguidos | A y B en vuelo; responden en cualquier orden | Cada uno conserva su valor y muestra su propio resultado | El fallo de uno no afecta al otro |
| El mismo selector dos veces | El segundo cambio llega antes de la primera respuesta | Se ve siempre lo último elegido; el segundo `PUT` sale tras la primera respuesta; «✔ Guardado» solo tras el último | Si falla el primero, no se muestra; si falla el último, vuelve al último valor guardado |
| Relectura con un cambio en vuelo | Se pulsa «Volver a leer herramientas» | Las dos siguen. Si el `PUT` termina antes que la relectura, la tabla conserva la política guardada y se vuelve a pedir el servidor | — |
| La relectura retira la herramienta en vuelo | Llega la relectura y después el `PUT` | La fila desaparece y la respuesta del `PUT` no la recupera | — |
| `GET` en vuelo al guardar | Salió antes de la respuesta del `PUT` | Se descarta y se vuelve a pedir | — |
| Herramienta retirada | `404`, `code` 7 | La fila sigue en la tabla con su error hasta releer; si tras la relectura la herramienta sigue ahí, el error se quita | «Esta herramienta ya no existe. Vuelve a leer las herramientas.» |
| Otro fallo | 500, red caída, `503` | Vuelve al valor anterior y se vuelve a pedir el servidor, por si llegó a guardarse | «No se pudo completar. Inténtalo de nuevo.» |
| Sesión de otro rol en otra pestaña | `403`, `code` 12 | Vuelve al valor anterior | «No tienes permiso para hacer esto.» |
| Cambio nuevo tras un aviso | Con «✔ Guardado» o un error a la vista | El aviso anterior se quita al cambiar | — |

**Decisiones (Francisco, 2026-12-31):**
- Cambios aprobados en pruebas congeladas, y ninguno más: en `server.test.tsx` (`AC3_un_Admin_ve_el_servidor_de_ejemplo_…`) y en `server.review.test.tsx` (`Revision_una_herramienta_normal_bloqueada_a_mano_…`), la política se comprueba en la opción elegida del selector «Política de {herramienta}», no en el texto de la fila. Los hace el autor de pruebas.
- La spec se mantiene entera, aunque pasa de 1.600 tokens.

</frozen-after-approval>

## Code Map

- `db/migrations/V005__tool_settings.sql` -- tabla, `CHECK` y permisos; bastan. `hp_bff` no puede bloquear filas de `tools` (`FOR SHARE` da `42501`), y no hace falta.
- `db/queries/bff/tools_list_by_server.sql` -- alias de columnas que espera `ToolRow`.
- `src/Holdpoint.Bff/Data/ServerRepository.cs` -- `ToolRow` se reutiliza; `ReadAsync` no cambia.
- `src/Holdpoint.Bff/Transformers/ServerTransformer.cs` -- `ToToolDto` ya calcula los valores efectivos: se reutiliza sin moverlo, porque lo usan pruebas congeladas.
- `src/Holdpoint.Bff/Controllers/ServersController.cs` -- patrón de `[RequireRoles(Role.Admin)]`, `[RequireJsonBody]`, `ModelState` y textos del OpenAPI.
- `src/Holdpoint.Bff/Transformers/UserTransformer.cs` -- `DisplayNameClaim`.
- `src/Holdpoint.Bff/Presentation/ProblemFactory.cs` -- falta `ToolNotFound()`; el código 7 ya existe en `ErrorCode`.
- `tests/Holdpoint.Bff.Tests/RolesPerEndpointTests.cs` -- recorre todos los endpoints: el nuevo entra solo.
- `src/panel/src/routes.tsx`, `navigation/screens.ts` -- `/servers/:id` exige `Role.Admin`. Cubre la parte del panel de AC-5 sin código nuevo.
- `src/panel/src/pages/Server/{Server.tsx,useRefreshServer.ts}` -- pantalla y escritura en caché de la relectura.
- `src/panel/src/components/{ToolTable,PolicyMark}/`, `ui/TextField/` -- tabla, marca y estilo de `campo-texto`.
- `src/panel/src/api/{client,queryClient}.ts` -- el `401` se trata en `MutationCache`: hay que usar `useMutation`.
- `src/panel/src/i18n/{errors.ts,es.json}` -- faltan los códigos 7 y 12. `i18n.test.tsx` rechaza claves compuestas.

## Tasks & Acceptance

**Execution:**
- [x] `db/queries/bff/tool_settings_upsert_policy.sql` -- guarda y devuelve la herramienta (#35).
- [x] `src/Holdpoint.Bff/{Data/ToolRepository,Services/ToolService,Controllers/ToolsController,Presentation/SetToolPolicyRequest}.cs`, `ProblemFactory.cs`, `Program.cs` -- el endpoint (#35).
- [x] `docs/openapi.yaml` -- se regenera con `HP_UPDATE_OPENAPI=1` (#35).
- [x] `src/panel/src/ui/{Select,SavedHint}/`, `components/PolicySelect/` -- componentes e historias (#36).
- [x] `src/panel/src/components/ToolTable/`, `pages/Server/`, `api/client.ts`, `i18n/` -- selector en la tabla, guardado y textos (#36).
- [x] Pruebas, todas del autor de pruebas y en ficheros nuevos -- una por criterio (`AC1_…`) y una por fila de la matriz (`Matriz_…`). Con PostgreSQL, `Category=Integration`.

**Acceptance Criteria:**
- AC-1. Given una herramienta activa sin ajustes, when un Admin envía `PUT /api/tools/{id}/policy` con `{ "policy": 2 }`, then recibe `200 Tool` con `policy` 2 y `policySource` 2, y `tool_settings` tiene `policy_override` 2, `classification_override` nulo y su `displayName` en `updated_by`.
- AC-2. Given la pantalla Servidor, when el Admin cambia un selector, then sale el `PUT` sin pulsar ningún botón; al responder, la marca pasa de «Propuesta» a «Manual» y «✔ Guardado» aparece en una región `role="status"` que ya existía vacía, y desaparece a los 3 segundos.
- AC-3a. Given una herramienta retirada, when se envía el `PUT`, then responde `404` `application/problem+json` con `code` 7 y `codeDesc` `tool_not_found`, y no cambia `tool_settings`.
- AC-3b. Given un `PUT` que falla con `code` 7, when llega la respuesta, then el selector vuelve al valor anterior, la marca no cambia y el texto de la matriz sale en la misma celda con `role="alert"`, asociado al selector con `aria-describedby`.
- AC-4. Given un cuerpo `{}`, `{ "policy": null }` o `{ "policy": 4 }`, when se envía, then responde `400` con `code` 19.
- AC-5. Given un Approver o un Auditor, when envía el `PUT`, then recibe `403` con `code` 12 y no se guarda nada. En el panel, un Approver que abre `/servers/{id}` ve «Sin permiso» y ningún selector. (Esta parte nace en verde, porque la ruta ya exige el rol: se comprueba con una mutación. `navigation.matrix.test.tsx` solo lo prueba con un Auditor.)
- AC-6. Given la tabla, when se buscan los selectores por su nombre accesible, then cada uno es «Política de {herramienta}», con las opciones «permitir», «bloquear» y «pedir aprobación» y su política elegida.
- AC-7. Given las historias de Storybook, when se pintan, then existen, en claro y oscuro, `PolicySelect` `Default`, `Saved` y `WithError`, `Select` `Default` y `SavedHint` `Default`.

## Implementation Notes

- Red: 24 pruebas en rojo (9 del bff y 15 del panel, con las 2 congeladas que se aprobó cambiar). La parte del panel de AC-5 nació en verde y se comprobó con una mutación. Green: 235 pruebas de .NET y 180 del panel, con los hashes de las pruebas sin cambios.
- Tras la revisión: tres arreglos en el panel y seis pruebas del autor (`Revision_…`). Una nació en rojo y cinco en verde, estas comprobadas con mutaciones. Suite final: 236 de .NET y 185 del panel.
- La cola de envíos va por `QueryClient`, no por pantalla: al salir y volver se mantiene el orden.
- Queda sin resolver, por decisión de la revisión: al salir de la pantalla con un cambio en vuelo, un fallo no se avisa; y tras un fallo que sí se guardó, el error sigue junto al valor nuevo hasta el siguiente cambio.
- Chromium 1248 con el build de producción y un bff simulado, en claro y oscuro, al momento y a los 2 s: el foco sigue en el selector al guardar, al fallar y con dos cambios por teclado; el orden de los envíos, la relectura con un cambio en vuelo y el ancho de las columnas son correctos. No se ha probado contra el compose ni se han ejecutado los humos, para no tocar el Holdpoint en marcha.

## Spec Change Log

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | ciega, casos límite | Si un `PUT` falla sin respuesta clara durante una relectura, esta descarta el `GET` que iba a decir si se guardó, y la tabla conserva lo antiguo | medium | patch, con prueba | `useRefreshServer` llama a `cancelQueries` y solo cuenta los envíos con éxito |
| 2 | ciega, casos límite | «✔ Guardado» se programa y puede pisar un cambio hecho en ese instante | low | patch | `isLast` se comprueba antes de `notifyManager.schedule`; basta con comprobarlo dentro |
| 3 | ciega | La línea de `Server.tsx` con la condición y `ToolTable` es ilegible | low | patch | Más de 180 caracteres |
| 4 | ciega | Sin prueba de «vale el último cambio» entre administradores | medium | patch (autor de pruebas) | Ninguna prueba cambia un `policy_override` que ya tuviera valor |
| 5 | verificación | Sin prueba de que el temporizador de «✔ Guardado» no borra un cambio posterior lento | medium | patch (autor de pruebas) | Quitar `clearTimeout` no rompe ninguna prueba |
| 6 | verificación | Sin prueba de que del `PUT` solo se copia la política | medium | patch (autor de pruebas) | Copiar la herramienta entera no rompe ninguna prueba |
| 7 | verificación | Sin prueba de que la cola se conserva al salir y volver | medium | patch (autor de pruebas) | Llevarla a un `useRef` no rompe ninguna prueba |
| 8 | verificación | Sin prueba de que un guardado anterior a la relectura no la pisa | medium | patch (autor de pruebas) | Quitar el filtro `savedBefore` no rompe ninguna prueba |
| 9 | ciega | El error de una herramienta retirada desaparece si otro `GET` (volver a la pestaña) quita la fila | low | rechazado | La tabla queda como el servidor, que es lo que pide el mensaje; conservar filas que ya no existen exige otro estado |
| 10 | ciega | Tras un fallo que sí se guardó, el error sigue junto al valor nuevo hasta el siguiente cambio | low | rechazado | La matriz fija el texto y volver a pedir el servidor; el valor y la marca que se ven son correctos. Mismo criterio que en la 1.3 |
| 11 | ciega, casos límite | Un `PUT` que no responde retiene los siguientes, sin aviso | low | rechazado | La espera tiene límite: nginx corta a los 60 s y Npgsql a los 30 s, y sale el error. EXPERIENCE.md no define un aviso de «guardando» |
| 12 | ciega, casos límite | Al salir de la pantalla con un cambio en vuelo y volver, se ve el valor anterior hasta la respuesta, y un fallo no se avisa | low | rechazado | El envío y su orden se mantienen; avisar fuera de la pantalla exigiría un aviso global, que la spec prohíbe |
| 13 | casos límite | Al cerrar la pestaña se pierde un segundo cambio en espera | low | rechazado | Hay que cerrarla antes de la primera respuesta; un `beforeunload` es un aviso emergente |
| 14 | ciega | Sin `display_name` se guardaría un autor vacío | low | rechazado | Toda cookie lo lleva, junto a los roles; `UserTransformer` ya hace lo mismo |
| 15 | ciega | `forgetRetired` no mira qué servidor se releyó | false | — | Ningún enlace lleva de un servidor a otro sin desmontar la pantalla |
| 16 | casos límite | Una política desconocida se vería como «permitir» | low | rechazado | El `CHECK` de la base y los enumerados generados la impiden; igual que en la 1.2 |
| 17 | ciega | Sin pruebas automáticas del foco | low | rechazado | jsdom no lo imita; comprobado en Chromium, ver las notas |
| 18 | ciega | Las pruebas del panel esperan 30 ms reales | low | rechazado | Las respuestas simuladas son inmediatas; no ha fallado ninguna vez |
| 19 | secretos | Sin hallazgos | — | — | — |

## Design Notes

- **SQL.** `INSERT … SELECT … FROM tools WHERE id = @id AND is_active ON CONFLICT (tools_id) DO UPDATE …`, dentro de un `WITH` cuyo `RETURNING` se une a `tools`. Sin filas, `404`. Probado en un PostgreSQL 18 desechable como `hp_bff`: con una retirada sin confirmar guarda sin esperar; con ella confirmada, no devuelve filas.
- **Cola por herramienta.** No se usa `scope` de TanStack Query: sus mutaciones en espera no salen mientras la pestaña está oculta, y un «bloquear» se quedaría sin enviar. Basta con encadenar promesas en la `mutationFn`.
- **Caché.** Del `PUT` solo se copian `policy` y `policySource`, a la herramienta con ese `id` si sigue en la lista: el resto puede ser más antiguo que una relectura. `isFetching` dice si hay un `GET` que descartar; sin él, guardar no pide nada más.
- **Teclado.** En Windows y Linux, las flechas sobre el selector cerrado cambian el valor a cada pulsación, así que pasar de «pedir aprobación» a «permitir» guarda antes «bloquear». Es seguro: ningún recorrido pasa por «permitir» sin querer.
- **Elegir la política ya propuesta** no emite cambio: aceptar la propuesta es no tocar nada (EXPERIENCE.md, UJ-1).

## Verification

**Commands:**
- `dotnet test` -- todo en verde, con Testcontainers.
- `cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook` -- sin errores.

**Manual checks:**
- En Chromium, con un bff simulado que responde al momento y a los 2 s, en claro y oscuro: el foco sigue en el selector al guardar, al fallar y con dos cambios por teclado; la relectura con un cambio en vuelo; un error largo no descoloca la tabla. Sin tocar los contenedores `holdpoint-*`.
