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
- Ni cambios en los comportamientos que la 2.1 dejó sin resolver, salvo el del guardado que da error y sí se hizo (ver la ampliación).
- Ni cambios en `docs/entregas/`, en `deferred-work.md` o en pruebas congeladas, salvo los aprobados abajo.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Misma clasificación que la derivada | `PUT` con ese valor | `200`, `classificationSource` `Manual` | — |
| Ya tenía ajustes | Fila con los dos valores puestos | Se actualiza la fila; la política no cambia | — |
| Cuerpo no válido | `classification` 0, 5, 1.5, `"2"` o `"Normal"`; sin cuerpo; cuerpo `null`; otro `Content-Type` | No se guarda nada | `400`, `code` 19 |
| `id` desconocido o que no es un UUID | Cuerpo válido | No se crea ninguna fila | `404`, `code` 7 |
| Política y después clasificación, sin esperar | El segundo cambio llega antes de la primera respuesta | El `PUT` de clasificación sale tras la respuesta del de política. Cada selector muestra siempre lo elegido, y al final la política es la elegida, `Manual` | Si falla el primero, el segundo sale igual. Al cambiar la política por el recálculo, el error de la política desaparece y sale «Recalculada: …» |
| Clasificación y después política, sin esperar | Ídem | Ídem: la política recalculada no se ve en el selector de política, que tiene un cambio pendiente | Si falla el de política, vuelve a la recalculada, «Propuesta», con el error y con «Recalculada: …» |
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

**Ampliación (Francisco, 2026-12-31, con la historia ya integrada):** el usuario tiene que saber si una acción suya recalcula la política, y a cuál.
- **Aviso visible.** Bajo el selector de política, «Recalculada: {política}», si la política propuesta de esa herramienta ha cambiado por corregir la clasificación o por una relectura que cambió su clasificación derivada (está en `changed`). Dura hasta el siguiente cambio en cualquiera de los dos selectores de esa herramienta, la siguiente relectura o salir de la pantalla. No mueve filas ni columnas.
- **Cuándo no sale.** Si la política es `Manual`, si la propuesta es la misma que antes o mientras hay un cambio de política pendiente en esa herramienta.
- **Lector de pantalla.** Una sola región `role="status"` de la pantalla, fuera de la tabla, invisible y siempre presente, dice «Política recalculada: {política}», o «{n} políticas recalculadas. Están marcadas en la tabla.» si son varias. Sin el nombre técnico de la herramienta. Tras una relectura, se rellena al cerrar el diálogo del resultado, porque lo que queda detrás de un diálogo modal no se anuncia.
- **Error de la política.** Solo se ve, con su borde rojo, mientras siga activa la política que había al fallar. Si cambia, desaparece.
- **Guardado que da error y sí se hizo.** En los dos selectores: cuando el servidor trae como `Manual` el valor elegido, el error se quita y sale «✔ Guardado» durante 3 segundos. Si con ello cambió la política propuesta, sale también «Recalculada: …».
- **Fuera.** Los cambios de otros administradores que lleguen con un `GET` no se avisan.
- Cambio aprobado en una prueba congelada más: `classification.matrix.test.tsx`, `Matriz_politica_y_despues_clasificacion_…`, caso «falla el primero»: el error de la política ya no se ve.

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

- AC-9. Given `edit_task` sin anotar y con política «Propuesta», when se guarda como «normal», then bajo su selector de política se ve «Recalculada: permitir», y la región invisible de la pantalla, que ya existía vacía, dice «Política recalculada: permitir». El aviso visible sigue pasados los 3 segundos de «✔ Guardado» y desaparece con el siguiente cambio en esa herramienta.
- AC-10. Given una herramienta con política `Manual`, u otra cuya política propuesta es la misma con la nueva clasificación, when se guarda la clasificación, then no sale ningún aviso de recálculo, ni visible ni en la región.
- AC-11. Given un cambio de política que falló y dejó su error a la vista, when se corrige la clasificación y la política recalculada es otra, then el error desaparece, el selector ya no es `aria-invalid` y se ve «Recalculada: …». Si la política activa no cambia, el error sigue.
- AC-12. Given un `PUT`, de política o de clasificación, que responde `500` pero sí se guardó, when llega el servidor con el valor elegido, then el error desaparece y sale «✔ Guardado» en ese selector; en el de clasificación, además, «Recalculada: …» si la política propuesta cambió.
- AC-13. Given una relectura que cambia la clasificación derivada de una herramienta con política «Propuesta», when termina, then su fila muestra «Recalculada: …» y, al cerrar el diálogo, la región dice a cuál; con dos o más, dice cuántas. Una herramienta con política `Manual` no lleva aviso.

**Execution, ampliación (#39):**
- [x] `src/panel/src/pages/Server/{useToolSettings,useRefreshServer}.ts`, `Server.tsx` -- recálculo, error ligado a la política activa, guardado confirmado y región invisible.
- [x] `src/panel/src/components/{ToolTable,PolicySelect}/`, `i18n/es.json` -- aviso visible y textos.
- [x] `_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md` -- la fila de los selectores y la de «Volver a leer herramientas» recogen los avisos.
- [x] Pruebas del autor en un fichero nuevo, `src/panel/src/recalculated.test.tsx`: AC-9 a AC-13, el aviso con un cambio de política pendiente que después falla, y el cambio aprobado en la congelada.

## Implementation Notes

- Red: 29 pruebas en rojo (11 del bff y 18 del panel, con 3 de las congeladas que se aprobó cambiar). Green: 247 de .NET y 200 del panel, con los hashes de las pruebas sin cambios.
- Tras la revisión: cuatro retoques y cinco pruebas del autor (`Revision_…`), en ficheros nuevos. Nacieron en verde y se comprobaron con siete mutaciones, todas detectadas. Suite final: 248 de .NET y 204 del panel.
- `servers.dialog.test.tsx`, `D8_…`, falló una vez con la suite de .NET y Storybook ejecutándose a la vez; a solas ha pasado siempre. No es de esta historia.
- `SavedHint` reserva 10ch en vez de 11: también la columna de la política mide 8 px menos.
- `useToolPolicies.ts` pasa a `useToolSettings.ts`, y `withPolicies`, a `withSaved`.
- Chromium 1248 con el build de producción y un bff simulado, en claro y oscuro, a 1024 y 1280 px, al momento y a los 2 s: el foco, el orden de los envíos, la relectura con un cambio en vuelo y el ancho de las columnas son correctos, también con un error largo. No se ha probado contra el compose ni se han ejecutado los humos, para no tocar el Holdpoint en marcha.
- La primera integración (merge 5fffddd) no avisaba del recálculo. Francisco pidió la ampliación, que se hace sobre ella.
- Ampliación, Red y Green: 7 pruebas en rojo, y después 210 del panel en verde. El aviso se compara también con la política que había al hacer el cambio, porque un `GET` puede traer la nueva antes que la respuesta (`recalculated.review.test.tsx`, 3 en rojo).
- Ampliación, revisión (filas 18 a 39): cuatro fallos arreglados con su prueba y seis comportamientos que ninguna prueba vigilaba (`recalculated.gaps.test.tsx`, 6 en rojo y 6 en verde, comprobadas con roturas a propósito). Suite final del panel: 226. El bff no cambia, así que la suite de .NET no se ha repetido.
- Añadido en la revisión, sin estar en los criterios: una relectura que da error pero sí se aplicó también avisa de las políticas que recalcula. Sale del encargo («cualquier cambio tiene que ser advertido»).
- Límites de la ampliación: si la relectura de un servidor responde con otro en pantalla, sus recálculos no se avisan al volver. Y si coinciden el error de la política y el aviso, la fila crece; las columnas no se mueven.
- Chromium, ampliación: mismas ocho combinaciones, con el aviso, la región invisible, el error y el aviso juntos y la relectura con 500. Tampoco se ha probado con un lector de pantalla real.
- Revisión de la épica 2: el aviso de un cambio hecho durante una relectura se conserva (`recalculated.reread.test.tsx`, 3 en rojo). Suite del panel: 229.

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
| 18 | ampliación: ciega, casos límite, verificación | Al pasar directamente de un servidor a otro con una relectura en vuelo o su diálogo abierto, los anuncios del segundo quedan callados y se borran sus avisos | medium | patch, con prueba | `onRead` no mira qué servidor está en pantalla y `held` solo se suelta al cerrar un diálogo que ahí no existe. Reproducido por la capa de verificación |
| 19 | ampliación: ciega, casos límite | Una relectura que da error pero sí se aplicó recalcula políticas sin avisar | medium | patch, con prueba | `onError` solo vuelve a pedir el servidor, y la gateway puede haber confirmado antes. Lo pedido admite una sola lectura: «cualquier cambio tiene que ser advertido» |
| 20 | ampliación: ciega | El aviso visible no está asociado a su selector | low | patch, con prueba | La región dice «Están marcadas en la tabla», y al recorrer los selectores no se oye cuáles |
| 21 | ampliación: casos límite | Dos clasificaciones seguidas con la misma política la anuncian dos veces | low | patch, con prueba | La segunda respuesta difiere de `policyWhenChosen` y vuelve a poner el aviso sin anunciar. Con las flechas del teclado es fácil de provocar |
| 22 | ampliación: ciega | Un error antiguo puede pasar a «✔ Guardado» si otro administrador guarda después el mismo valor | low | rechazado | Es así, pero hace falta la misma herramienta y el mismo valor con el error aún a la vista; lo elegido queda guardado de verdad. El arreglo exige distinguir lecturas |
| 23 | ampliación: ciega | `failure.reads` también cuenta las escrituras en caché, y su comentario dice otra cosa | low | patch | `dataUpdateCount` sube con `setQueryData`. Se corrige el comentario; el `GET` que sigue al fallo deja el valor bueno |
| 24 | ampliación: ciega | Se avisa de la política intermedia con otra clasificación pendiente | low | rechazado | La política cambia de verdad en pantalla, y se pidió avisar de cualquier cambio |
| 25 | ampliación: ciega | Se avisa aunque la política acabe siendo la del principio | low | rechazado | Ya se había anunciado la intermedia: sin el segundo aviso, lo último que se oye sería falso. Lo fija `Revision_dos_clasificaciones_seguidas_…` |
| 26 | ampliación: ciega, casos límite | Un aviso oculto reaparece si la política se va y vuelve | low | rechazado | Hacen falta dos cambios de otro administrador en la misma herramienta con la pantalla abierta |
| 27 | ampliación: ciega | Cambiar una herramienta vacía el anuncio de otra | low | rechazado | El aviso visible sigue, y la región ya había cambiado antes. No consta que un lector lo pierda |
| 28 | ampliación: ciega | Faltan pruebas de varios comportamientos prometidos | medium | patch (autor de pruebas) | Las filas 33 a 38 los recogen. Que el error siga si no se guardó ya lo prueban las de la matriz |
| 29 | ampliación: ciega | DESIGN.md y la sección de accesibilidad de EXPERIENCE.md no nombran «Recalculada» | low | patch | Líneas 361 y 202. Sin historia nueva de Storybook: van las variantes principales |
| 30 | ampliación: ciega | `PolicySelect` repite el texto de cada política que ya da `policyText`; ayudantes repetidos y esperas reales en las pruebas | low | patch lo primero; rechazado el resto | Dos sitios con la misma correspondencia. Las pruebas están congeladas y funcionan |
| 31 | ampliación: casos límite | De dos clasificaciones que fallan, si solo se guardó la primera no se avisa | low | rechazado | Exige dos fallos seguidos con distinto resultado |
| 32 | ampliación: casos límite | Una relectura anterior puede borrar el error de un guardado que sí se hizo, y luego no sale «✔ Guardado» | low | rechazado | La política queda bien y como «Manual»; solo falta la confirmación |
| 33 | ampliación: verificación | Sin prueba de que el anuncio se vacía con el siguiente cambio | medium | patch (autor de pruebas) | Quitarlo no rompe ninguna prueba |
| 34 | ampliación: verificación | Sin prueba de que una relectura quita los avisos anteriores | medium | patch (autor de pruebas) | Dos mutaciones sin detectar |
| 35 | ampliación: verificación | Sin prueba de que la relectura no avisa de lo que cambió otro administrador | medium | patch (autor de pruebas) | Quitar la condición de `changed` no rompe ninguna prueba |
| 36 | ampliación: verificación | Sin prueba de que el aviso desaparece si un `GET` trae otra política | medium | patch (autor de pruebas) | Mutación sin detectar, también en las propias |
| 37 | ampliación: verificación | Sin prueba de que una propuesta igual a lo elegido no se da por guardada | medium | patch (autor de pruebas) | Quitar la condición `Manual` de `isStored` no rompe ninguna prueba |
| 38 | ampliación: verificación | Sin prueba de que el mismo texto se anuncia dos veces | medium | patch (autor de pruebas) | Quitar la `key` no rompe ninguna prueba |
| 39 | ampliación: secretos | Sin hallazgos | — | — | Tampoco gitleaks sobre el diff |
| 40 | revisión de la épica 2 | Una relectura en marcha borra el aviso «Recalculada» de lo guardado mientras leía | low | patch, con prueba | `replace` sustituía todos los avisos. Aprobado por Francisco el 2027-01-02 |
| 41 | revisión de la épica 2 | Con dos cambios de política seguidos, el primero con error pero guardado y el segundo fallido, el error desaparece sin explicación | low | rechazado | Hacen falta dos fallos seguidos con distinto resultado, el valor que se ve es el real y cumple AC-11. Francisco decide dejarlo |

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
