---
title: 'Historia 2.2: Corregir la clasificación de una herramienta'
type: 'feature'
created: '2026-12-31'
status: 'done'
baseline_commit: '3745f60d561e1e163ee786619fa35b8be63765b0'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-2-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La clasificación sale de las anotaciones del servidor, que pueden faltar o no ser ciertas, y el administrador no puede corregirla (FR-8).

**Approach:** `PUT /api/tools/{id}/classification` en el bff y un segundo selector por herramienta en la pantalla Servidor, que guarda al cambiarlo. La política propuesta se recalcula sola. Issue #37, tickets #38 y #39.

## Boundaries & Constraints

**Always:**
- Guardar la clasificación escribe solo `classification_override`, `updated_by` y `updated_at`. Nunca `policy_override`, ni siquiera cuando cambia la política propuesta.
- Comprobar que la herramienta está activa, guardar y leer la respuesta es una sola sentencia SQL, sin bloquear `tools`. Entre dos administradores vale el último cambio.
- El cuerpo se valida antes que el `id`.
- La política que se ve tras guardar es la que devuelve el bff: el panel no repite la regla de la propuesta.
- **Orden.** Los cambios de una misma herramienta, de política o de clasificación, comparten cola: salen de uno en uno, en el orden en que se hicieron. Los de herramientas distintas, en paralelo.
- **Qué se copia.** De un `PUT` de política, solo `policy` y `policySource`, como hasta ahora. De uno de clasificación, `classification`, `classificationSource`, `policy` y `policySource`. Nunca el nombre ni la descripción.
- Cada selector tiene su propio valor pendiente, su aviso, su error y su plazo: los de uno no quitan los del otro.
- Ningún selector se desactiva.

**Never:**
- Ni efecto en el agente (épica 3), ni opción para volver a la clasificación derivada.
- Ni migraciones (`V005` ya tiene la columna y los permisos), dependencias, códigos de error o avisos emergentes nuevos.
- Ni cambios en los tres comportamientos que la 2.1 dejó sin resolver: el selector nuevo los hereda tal cual.
- Ni cambios en `docs/entregas/`, en `deferred-work.md` o en pruebas congeladas, salvo los aprobados abajo.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Misma clasificación que la derivada | `PUT` con ese valor | `200`, `classificationSource` `Manual` | — |
| Ya tenía ajustes | Fila con los dos valores puestos | Se actualiza la fila; la política no cambia | — |
| Cuerpo no válido | `classification` 0, 5, 1.5, `"2"` o `"Normal"`; sin cuerpo; cuerpo `null`; otro `Content-Type` | No se guarda nada | `400`, `code` 19 |
| `id` desconocido o que no es un UUID | Cuerpo válido | No se crea ninguna fila | `404`, `code` 7 |
| Política y después clasificación, sin esperar | El segundo cambio llega antes de la primera respuesta | El `PUT` de clasificación sale tras la respuesta del de política. Cada selector muestra siempre lo elegido, y al final la política es la elegida, `Manual` | Si falla el primero, el segundo sale igual y el error queda junto al suyo |
| Clasificación y después política, sin esperar | Ídem | Ídem: la política recalculada no se ve en el selector de política, que tiene un cambio pendiente | Si falla el de política, vuelve a la política recalculada, «Propuesta» |
| La clasificación dos veces | Ídem | Se ve lo último elegido; «✔ Guardado», solo tras el último | Si falla el último, vuelve a la última clasificación guardada, con su política |
| Relectura con un cambio de clasificación en vuelo | El `PUT` termina antes que la relectura | La tabla conserva la clasificación guardada y su política, y se vuelve a pedir el servidor | — |
| Durante una relectura se guardan los dos ajustes | Terminan los dos antes que ella | Se conservan los dos | — |
| La relectura termina antes que el `PUT` | Trae la clasificación derivada | Se ve lo elegido y, al responder, queda `Manual`. Si la relectura retiró la herramienta, el `PUT` no la recupera | — |
| `GET` en vuelo al guardar | Salió antes de la respuesta | Se descarta y se vuelve a pedir | — |
| Otro fallo | 500, red caída, `503` | Vuelve la clasificación anterior, la política no cambia, y se vuelve a pedir el servidor | «No se pudo completar. Inténtalo de nuevo.» |
| Sesión de otro rol en otra pestaña | `403`, `code` 12 | Vuelve al valor anterior | «No tienes permiso para hacer esto.» |

**Decisiones (Francisco, 2026-12-31):**
- «Sin anotar» se puede elegir a mano: el selector ofrece los cuatro valores y la API los admite.
- La clasificación corregida lleva la marca «Manual», tenue como la de la política. La derivada no lleva ninguna. La marca sale de `classificationSource`, así que aparece al responder el `PUT`, no al elegir.
- El selector lleva «✔ Guardado» y la etiqueta «Clasificación de {herramienta}». La marca y el aviso van debajo del selector, en una línea con el hueco reservado.
- Cambios aprobados en pruebas congeladas, y ninguno más. Los hace el autor de pruebas:
  - `policy.test.tsx`, `AC2_…`: la región `status` se busca en la celda del selector de política.
  - `policy.test.tsx`, `AC6_…`: se cuentan solo los selectores «Política de …».
  - `policy.review.test.tsx`, `Revision_la_respuesta_del_PUT_no_pisa_la_clasificacion_…`: la clasificación se comprueba en la opción elegida de su selector.
  - `server.test.tsx`, `AC3_…`: ídem.
  - `server.review.test.tsx`, `Revision_una_herramienta_normal_bloqueada_a_mano_…`: ídem, y «Manual» se comprueba en cada una de las dos celdas.
  - `test/policy.ts`, ayudantes `status` y `alert`: se limitan a la celda del selector de política.
- La spec se mantiene entera, aunque pasa de 1.600 tokens.

</frozen-after-approval>

## Code Map

- `db/queries/bff/tool_settings_upsert_policy.sql` -- patrón de la consulta nueva; devuelve ya las columnas de `ToolRow`.
- `src/Holdpoint.Bff/{Controllers/ToolsController,Services/ToolService,Data/ToolRepository}.cs`, `Presentation/SetToolPolicyRequest.cs` -- patrón que se repite, con `ProblemFactory.ToolNotFound()` y `[RequireJsonBody]`.
- `src/Holdpoint.Bff/Transformers/ServerTransformer.cs` -- `ToToolDto` ya calcula la propuesta sobre la clasificación efectiva: no cambia.
- `tests/Holdpoint.Gateway.Tests/RefreshTests.cs` -- `AC4_si_cambian_las_anotaciones_…` ya prueba que la relectura real no toca `tool_settings`.
- `tests/Holdpoint.Bff.Tests/RefreshIntegrationTests.cs` -- doble de la gateway para AC-4. `RolesPerEndpointTests.cs` recoge solo el endpoint nuevo.
- `src/panel/src/pages/Server/useToolPolicies.ts` -- cola, avisos y caché. `withPolicies` se queda con la última respuesta por herramienta: con dos ajustes hay que aplicarlas todas, en orden y según su tipo.
- `src/panel/src/pages/Server/useRefreshServer.ts` -- usa `policyMutationKey` y `withPolicies`: tiene que ver los dos tipos de envío.
- `src/panel/src/components/{ToolTable,PolicySelect}/`, `ui/{Select,SavedHint}/` -- tabla y piezas que se reutilizan.
- `src/panel/src/i18n/es.json` -- `classification.1` a `.4` ya existen.
- `docs/api.md` -- el endpoint ya está descrito.

## Tasks & Acceptance

**Execution:**
- [x] `db/queries/bff/tool_settings_upsert_classification.sql` -- guarda y devuelve la herramienta (#38).
- [x] `src/Holdpoint.Bff/{Data/ToolRepository,Services/ToolService,Controllers/ToolsController,Presentation/SetToolClassificationRequest}.cs` -- el endpoint (#38).
- [x] `docs/openapi.yaml` -- se regenera con `HP_UPDATE_OPENAPI=1` (#38).
- [x] `src/panel/src/components/ClassificationSelect/` -- componente e historias; comparte con `PolicySelect` el estilo del error (#39).
- [x] `src/panel/src/pages/Server/` -- `useToolPolicies.ts` pasa a `useToolSettings.ts`, con los dos ajustes; `useRefreshServer.ts` y `Server.tsx` lo usan (#39).
- [x] `src/panel/src/{components/ToolTable/,api/client.ts,i18n/es.json}` -- selector en la tabla, petición y textos (#39).
- [x] `_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md` -- la fila «Selectores de política y clasificación» recoge la marca de la clasificación, que hoy no menciona (#39).
- [x] Pruebas, todas del autor de pruebas y en ficheros nuevos, salvo los cambios aprobados -- una por criterio (`AC1_…`) y una por fila de la matriz (`Matriz_…`). Con PostgreSQL, `Category=Integration`.

**Acceptance Criteria:**
- AC-1. Given una herramienta activa sin ajustes, when un Admin envía `PUT /api/tools/{id}/classification` con `{ "classification": 2 }`, then recibe `200 Tool` con `classification` 2 y `classificationSource` 2, y `tool_settings` tiene `classification_override` 2, `policy_override` nulo y su `displayName` en `updated_by`.
- AC-2a. Given `edit_task` sin anotar y sin política manual, when se clasifica como normal, then la respuesta lleva `policy` 1 y `policySource` 1, y un `GET` del servidor también.
- AC-2b. Given la pantalla Servidor con `edit_task` sin anotar, when el Admin elige «normal», then sale el `PUT` sin pulsar ningún botón y, al responder, su política pasa a «permitir» y sigue «Propuesta».
- AC-3a. Given una herramienta con `policy_override` 2, when se cambia su clasificación, then la respuesta lleva `policy` 2 y `policySource` 2, y `policy_override` sigue en 2.
- AC-3b. Given esa herramienta en la pantalla, when se cambia su clasificación, then su política sigue en «bloquear», «Manual».
- AC-4. Given una herramienta clasificada a mano con el `PUT`, when una relectura cambia su clasificación derivada, then la respuesta de la relectura la trae con la clasificación manual y `classificationSource` 2.
- AC-5a. Given un cuerpo `{}`, `{ "classification": null }` o `{ "classification": 5 }`, when se envía, then responde `400` con `code` 19.
- AC-5b. Given una herramienta retirada, when se envía el `PUT`, then responde `404` con `code` 7 y no cambia `tool_settings`.
- AC-5c. Given un Approver o un Auditor, when envía el `PUT`, then recibe `403` con `code` 12 y no se guarda nada.
- AC-5d. Given un `PUT` que falla con `code` 7, 12 o 19, when llega la respuesta, then el selector vuelve al valor anterior, la política no cambia y el texto del error sale en la celda de la clasificación con `role="alert"`, asociado al selector con `aria-describedby`.
- AC-6. Given la tabla, when se buscan los selectores por su nombre accesible, then hay un «Clasificación de {herramienta}» en cada fila con su clasificación elegida; al guardar, «✔ Guardado» aparece en su celda, en una región `role="status"` que ya existía vacía, y desaparece a los 3 segundos.
- AC-7. Given una herramienta con la clasificación derivada, cuya celda no lleva marca, when se guarda una clasificación, then su celda pasa a mostrar «Manual», y la marca de la política no cambia. Si el `PUT` falla, no aparece.
- AC-8. Given las historias de Storybook, when se pintan, then existen, en claro y oscuro, `ClassificationSelect` `Default`, `Saved` (con la marca «Manual») y `WithError`.

## Implementation Notes

- Red: 29 pruebas en rojo (11 del bff y 18 del panel, con 3 de las congeladas que se aprobó cambiar). Green: 247 de .NET y 200 del panel, con los hashes de las pruebas sin cambios.
- Tras la revisión: cuatro retoques y cinco pruebas del autor (`Revision_…`), en ficheros nuevos. Nacieron en verde y se comprobaron con siete mutaciones, todas detectadas. Suite final: 248 de .NET y 204 del panel.
- `servers.dialog.test.tsx`, `D8_…`, falló una vez con la suite de .NET y Storybook ejecutándose a la vez; a solas ha pasado siempre. No es de esta historia.
- `SavedHint` reserva 10ch en vez de 11: también la columna de la política mide 8 px menos.
- `useToolPolicies.ts` pasa a `useToolSettings.ts`, y `withPolicies`, a `withSaved`.
- Chromium 1248 con el build de producción y un bff simulado, en claro y oscuro, a 1024 y 1280 px, al momento y a los 2 s: el foco, el orden de los envíos, la relectura con un cambio en vuelo y el ancho de las columnas son correctos, también con un error largo. No se ha probado contra el compose ni se han ejecutado los humos, para no tocar el Holdpoint en marcha.
- Queda sin resolver, por decisión de la revisión: que la política cambie sola no se anuncia al lector de pantalla, y el error de un cambio de política fallido sigue en su celda aunque después se recalcule la política.

## Spec Change Log

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | ciega | DESIGN.md dice que la marca va «a su lado»; ahora la de la clasificación va debajo | low | patch | Línea 361, sin actualizar. Se corrige el texto |
| 2 | ciega, verificación | Sin prueba de que guardar la clasificación no espera a una retirada sin confirmar | medium | patch (autor de pruebas) | La de la 2.1 ejecuta otra consulta; ninguna de la clasificación abre una transacción |
| 3 | ciega, verificación | Sin prueba de que releer quita el error de herramienta retirada del selector de clasificación | medium | patch (autor de pruebas) | Quitar esa rama de `forgetRetired` no rompe ninguna prueba |
| 4 | ciega, verificación | Sin prueba de que cada selector tiene su propio plazo y su propio aviso | medium | patch (autor de pruebas) | Un plazo por herramienta no rompe ninguna prueba, y dejaría «✔ Guardado» fijo |
| 5 | ciega, verificación | `setToolClassification` no comprueba todos los campos, ni hay prueba de un 200 que no sea una herramienta | low | rechazado | El contrato del bff la devuelve siempre entera; mismo criterio que `setToolPolicy` |
| 6 | ciega | El error de un cambio de política fallido sigue junto a la política recalculada después | low | rechazado | Lo fija la matriz: «el error queda junto al suyo». Es una variante de uno de los tres comportamientos de la 2.1 que no se cambian sin preguntar |
| 7 | ciega | Que la política cambie sola no se anuncia al lector de pantalla | low | rechazado | EXPERIENCE.md solo pide anunciar «Guardado». Se le cuenta a Francisco |
| 8 | ciega | La marca «Manual» no está asociada a su selector | low | rechazado | Igual que la marca de la política desde la 1.2; se lee al recorrer la celda |
| 9 | ciega | La historia de `ToolTable` no enseña una clasificación corregida | low | rechazado | La enseña `ClassificationSelect` `Saved`; Storybook va con las variantes principales |
| 10 | ciega | La prueba de AC-8 no mira el contenido de `Default` y `WithError` | low | rechazado | AC-8 pide que existan; el error y la ausencia de marca los prueban AC-5d y AC-7 |
| 11 | ciega | `show` y `save` repiten la misma actualización del estado | low | patch | Dos sitios que cambiar a la vez en `useToolSettings.ts` |
| 12 | ciega | `withSaved` depende del orden y la relectura no lo dice; falta probar política y después clasificación | low | patch, con prueba | `findAll` devuelve las mutaciones por orden de creación, que por herramienta es el de guardado |
| 13 | casos límite | Una respuesta lenta puede tapar un cambio de otro administrador que ya trajo una relectura | low | rechazado | Límite aceptado al aprobar la spec, el mismo de la 2.1 (ver las notas de diseño) |
| 14 | casos límite | No se puede fijar como manual la clasificación derivada eligiendo la misma opción | low | rechazado | Un selector nativo no emite cambio; mismo comportamiento que la política en la 2.1 |
| 15 | verificación | Sin prueba de que la respuesta de clasificación no copia el nombre ni la descripción | medium | patch (autor de pruebas) | Copiar la herramienta entera no rompe ninguna prueba |
| 16 | secretos | Sin hallazgos | — | — | — |
| 17 | Chromium | A 1024 px la descripción mide 105 px, no 118, y parte palabras | low | patch | El hueco de «✔ Guardado» reserva 11ch y el texto ocupa menos de 10ch |

## Design Notes

- **Una sola cola por herramienta.** Con dos colas, las respuestas podrían llegar en otro orden que los guardados, y la de clasificación traería una política anterior. En cola, cada respuesta incluye ya todo lo que esta pestaña guardó antes.
- **Por qué el `PUT` de política no copia la clasificación.** Puede ser anterior a una relectura que cambió la derivada (prueba de la revisión de la 2.1). La corregida no tiene ese problema: no depende de la derivada, y tampoco la política que sale de ella.
- **Límite aceptado, el mismo de la 2.1.** Si otro administrador cambia la política de esa herramienta entre nuestro guardado y la respuesta, y una relectura ya la trajo, la respuesta la tapa hasta el siguiente `GET`. La base queda bien.
- **Ancho.** Medido en Chromium con un selector provisional: con la marca y el aviso debajo, la descripción mide 118 px a 1024 y 310 a 1280 (120 y 312 en la versión final); con la marca a la derecha del selector, 94 y 269. El hueco se reserva siempre: si no, la columna se movería al aparecer «Manual».
- **Pruebas congeladas.** Comprobado con un selector provisional fijo en «sin anotar» y en «solo lectura», ya retirado: 3 de 185 en rojo las dos veces, y `server.review.test.tsx` también con la marca «Manual». Las que siguen en verde sin comprobar nada salen de ahí y de leer los ayudantes.

## Verification

**Commands:**
- `dotnet test` -- todo en verde, con Testcontainers.
- `cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook` -- sin errores.

**Manual checks:**
- En Chromium, con un bff simulado que responde al momento y a los 2 s, en claro y oscuro, a 1024 y 1280 px: el foco sigue en el selector al guardar, al fallar y al pasar de uno a otro con el teclado; las columnas no se mueven al aparecer el aviso ni al cambiar la política sola; un error largo no descoloca la tabla. Sin tocar los contenedores `holdpoint-*`.
