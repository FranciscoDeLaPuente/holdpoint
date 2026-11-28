---
title: "Revisión: conciliación de la arquitectura con la UX"
reviewed:
  - ../ARCHITECTURE-SPINE.md
  - ../../../../../docs/api.md
  - ../../../../../docs/modelo-datos.md
inputs:
  - ../../../ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md
  - ../../../ux-designs/ux-holdpoint-2026-11-27/DESIGN.md
created: 2026-11-28
---

# Revisión: ¿da la arquitectura soporte a toda la UX?

## Veredicto

**Casi.** La arquitectura cubre el núcleo de la UX (Bandeja en tiempo real, decisiones con concurrencia, Sesión con línea de tiempo, Servidor con «Propuesta»/«Manual», Ajustes, textos de error al agente y las dos preguntas abiertas). Quedan seis huecos que obligarían al panel a adivinar o a pedir datos que su rol no puede leer, y una docena de detalles menores. Ninguno cambia el paradigma: todos se arreglan con un campo, una fila de tabla o una frase en `docs/api.md` o en el spine.

Contexto que no se cuenta como fallo: identificadores en inglés (AD-16) y panel sin librería de componentes (convención «Panel»).

## Huecos importantes

### H1. «En curso» no tiene definición ni dato (Alta)

- **UX:** la Sesión muestra la etiqueta «En curso» y añade eventos al final sin recargar (State Patterns, «Sesión en curso»).
- **Arquitectura:** `modelo-datos.md` dice que la UX usará `sessions.last_activity_at` para «En curso», pero no fija ningún umbral ni regla, y no existe fin de sesión (`ended_at`) ni campo `isActive` en `GET /api/sessions` o `GET /api/sessions/{id}`. Cada desarrollador elegiría un umbral distinto, y una sesión cuyo transporte MCP ya se cerró seguiría «En curso» hasta que pase ese tiempo.
- **Corrección:** añadir `sessions.ended_at` (`timestamptz` null), que escribe la gateway cuando el SDK cierra la sesión MCP (DELETE del cliente o caducidad por inactividad del transporte con estado), con su evento `SessionEnded`; exponer `endedAt` e `isActive` (`endedAt == null`) en el resumen de sesión. Si se prefiere no tocar el modelo, fijar en el spine el umbral exacto (p. ej. «sin actividad en los últimos N min») y que la api devuelva `isActive` ya calculado, para que el panel no lo deduzca.

### H2. El responsable no puede leer la espera máxima que muestra la Bandeja (Alta)

- **UX:** la cabecera de la Bandeja dice «3 llamadas esperando · caducan a los 5 min» (Voice and Tone y maqueta `key-inbox.html`).
- **Arquitectura:** `GET /api/settings` es solo de Admin. Un responsable que no es administrador recibe `403`, y no hay otro sitio donde venga `maxWaitMinutes`. Deducirlo de `expiresAt - heldAt` de una petición no sirve si la espera máxima cambió después (AD-5: las pendientes conservan su plazo) o si no hay pendientes.
- **Corrección:** permitir `GET /api/settings` a Admin **o** Approver (la escritura sigue solo para Admin), o incluir `maxWaitMinutes` en `GET /api/auth/me` o en una envoltura de `GET /api/calls?status=pending`. La primera es la más simple.

### H3. El veredicto omitido no queda registrado de forma explícita (Media-Alta)

- **UX:** en la línea de tiempo, la etiqueta **Veredicto** muestra el veredicto «o "Sin supervisor: solo lectura" o "Sin supervisor: bloqueada por política"» (Component Patterns, UJ-4 paso 3).
- **Arquitectura:** cuando no se llama al supervisor no hay evento `VerdictIssued`, y `tool_calls.verdict` queda `null`. El panel tendría que inferir el motivo combinando `PolicyApplied.classification`/`policy` con la ausencia de un evento, regla de FR-11 que vive en `Gateway.Core` y que el panel duplicaría (justo lo que AD-9 quiere evitar). Además el spine no dice si en la sesión sin objetivo (AD-8: `Unavailable` + «Sin objetivo declarado») se inserta `VerdictIssued`, ni si `tool_calls.verdict` se rellena en ese caso.
- **Corrección:** la gateway inserta siempre un `VerdictIssued` por llamada, con `payload` `{ verdict: fits | doesNotFit | unavailable | skipped, explanation, skipReason: readOnly | blockedByPolicy | null }` (o un evento `VerdictSkipped { reason }`). Añadir a `tool_calls` `verdict_skip_reason`, o permitir `Skipped` en `verdict`. Dejar escrito que la sesión sin objetivo también inserta `VerdictIssued` con `unavailable` y la explicación «Sin objetivo declarado».

### H4. «Ya la resolvió {usuario}» y la carrera con la caducidad (Media-Alta)

- **UX:** si otro responsable ya decidió, la acción no se aplica y la petición pasa a «Resueltas» con «Ya la resolvió {usuario}: {aprobada o rechazada}» (FR-14). La cuenta atrás baja cada segundo hasta 0:00 y la petición pasa a «⏱ Caducada».
- **Arquitectura:**
  1. `POST /api/calls/{id}/approve` devuelve `409 already_resolved` con `{ status, decidedBy }`, pero `reject` solo dice `409 already_resolved` sin cuerpo. Tampoco se dice qué pasa si el estado final es `expired` o `cancelledByAgent` (`decidedBy` es `null`; el texto «Ya la resolvió {usuario}» no encaja).
  2. La transición de AD-4 es `WHERE status = 'Pending'`, sin mirar `expires_at`. La gateway aplica `Expired` en su tick de 10 s o en el barrido, así que durante hasta ~10 s después de que el panel muestre 0:00 la api acepta una aprobación y la llamada llega al servidor pasada la espera máxima (contradice FR-16).
- **Corrección:** ambos endpoints devuelven en el `409` la `HeldCall` completa (o al menos `{ status, decidedBy, decidedAt }`), y el panel elige el texto según `status` (aprobada/rechazada → «Ya la resolvió…»; caducada/cancelada → su estado). En AD-4, las transiciones de la api añaden `AND expires_at > now()`; si no afecta a ninguna fila porque venció, la api responde `409` con `code: expired` (y puede aplicar ella misma `Expired`, o dejarlo a la gateway). Fijar también en AD-5 que la caducidad se aplica en `expires_at` (temporizador), no en el siguiente tick.

### H5. Tiempo real fuera de la Bandeja: quién publica y quién escucha (Media)

- **UX:** el título «({n}) {Pantalla} · Holdpoint», la insignia y la notificación del navegador funcionan **en todas las pantallas** del responsable; las peticiones caducadas y canceladas pasan a «Resueltas» sin recargar; la Sesión en curso recibe los eventos nuevos.
- **Arquitectura:**
  1. AD-2 lista los canales pero no dice quién publica cada uno. Solo el diagrama muestra a la api publicando `calls:resolved` tras rechazar. No está escrito que la gateway publique `calls:resolved` tras `Expired`/`CancelledByAgent`, ni `sessions:event` tras cada evento, ni que la api publique `sessions:event` para `CallApproved`/`CallRejected`. Sin eso, «⏱ Caducada», «⊘ Cancelada por el agente» y la Sesión en curso no llegan al panel.
  2. No se dice que el panel abre la conexión al hub al entrar, para cualquier pantalla (no solo en la Bandeja), que es lo que necesitan el contador y las notificaciones.
  3. Los grupos de SignalR se pierden al reconectar: `approvers` se recupera en `OnConnectedAsync`, pero `session:{id}` no. La api solo dice «el panel vuelve a pedir la lista».
- **Corrección:** tabla en AD-2 o en `docs/api.md` (Internas) con publicador por canal: `calls:held` → gateway; `calls:resolved` → quien gane la transición de AD-4 (api o gateway); `sessions:event` → quien inserte el evento (los dos). En la convención «Tiempo real»: el panel conecta al hub tras el login si el usuario es Approver o va a abrir una Sesión; al reconectar vuelve a llamar a `JoinSession` y recarga `GET /api/sessions/{id}/events` y el resumen, descartando duplicados por `id`.

### H6. El «motivo» de los fallos de alta y relectura no tiene campo ni clave (Media)

- **UX:** «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.», y lo mismo al volver a leer herramientas. Los textos viven en un fichero con claves (NFR-5).
- **Arquitectura:** `POST /api/servers` y `/refresh` devuelven `422` «con el motivo», pero la forma de error definida es `{ type, title, status, code }`: no hay `detail` ni otro campo para el motivo, y no se dice si el motivo es una clave traducible o texto libre (posiblemente un mensaje de excepción en inglés de `HttpClient`). Además `/refresh` solo prevé `server_unreachable`, aunque el servidor también puede dejar de ser MCP válido.
- **Corrección:** añadir a la extensión de `ProblemDetails` un `detail` (texto técnico, mostrado tal cual en `{motivo}`) y, si se quiere traducir, un `reason` con valores cerrados (`timeout`, `connection_refused`, `dns`, `tls`, `unauthorized`, `invalid_mcp_response`). Que `/refresh` admita también `not_an_mcp_server`. Listar en `docs/api.md` todos los `code` que el panel debe tener en su fichero de textos.

## Huecos menores

| # | UX | Falta o ambigüedad | Corrección propuesta |
| --- | --- | --- | --- |
| M1 | Cuenta atrás `m:ss` y urgente a 60 s | El panel calcula con `expiresAt` y el reloj del navegador; un desfase de reloj adelanta o retrasa la urgencia | Devolver `serverTime` en las respuestas de llamadas (o la cabecera `Date`) y que el panel corrija el desfase |
| M2 | «2 nuevas, 1 retirada» | `{ added, retired }` no dice si son números o listas | Fijar `added: int, retired: int` (o listas de nombres, si se quieren mostrar) |
| M3 | Las retiradas salen de la tabla del Servidor | `GET /api/servers/{id}` no dice si `tools` incluye las inactivas | Escribir que solo devuelve `is_active = true` |
| M4 | La petición muestra el objetivo con el que se juzgó | `HeldCall.goal` sale de `sessions.current_goal` (vigente), no del objetivo con el que se pidió el veredicto; si cambia, la Bandeja enseña uno distinto | Guardar `goal_applied` en `tool_calls` (o en `VerdictIssued`) y devolver ese en `HeldCall` |
| M5 | Resumen de la Sesión en curso | Los contadores (`callCount`, `heldCount`, `humanApprovalRate`) cambian con los eventos, pero `sessionEvent` no los trae | Dejar escrito que el panel recarga el resumen al recibir `sessionEvent` (o incluirlo en el mensaje) |
| M6 | Login y vuelta a la ruta pedida, incluido `?call={id}`; notificación que navega a `/inbox?call={id}` | No se dice que nginx sirva `index.html` para las rutas del panel (fallback de SPA), ni qué hace el panel con un `401` a media sesión o en el hub | En AD-15: `try_files … /index.html` para todo lo que no sea `/api` ni `/hubs`. En la convención «Panel»: `401` → `/login?returnTo=…` |
| M7 | `?call={id}` con un id que no existe | `GET /api/calls/{id}`, `approve` y `reject` no declaran `404` | Añadir `404 call_not_found` |
| M8 | «Caducada: nadie decidió en {espera máxima}.» | Formato de `{maxWait}` sin fijar | Fijar «{n} min» en los textos de `Domain` |
| M9 | Lista de Sesiones | Sin orden definido | Más reciente primero (`startedAt` desc). No hacen falta filtros ni paginación: la UX no los pide |
| M10 | Textos con clave (NFR-5) | «Sin objetivo declarado» aparece como texto guardado en la explicación del veredicto y como texto del panel para el objetivo vacío: dos fuentes | Aceptable; o guardar la explicación con una clave y que el panel la traduzca |
| M11 | Bandeja en orden de caducidad con «Resueltas» | `?status=resolved&since=` no dice por qué fecha filtra | `decidedAt >= since` (la gateway ya escribe `decided_at` al caducar o cancelar) |

## Lo que sí está cubierto

| UX | Dónde lo da la arquitectura |
| --- | --- |
| Rutas del panel en inglés y textos en JSON con claves | AD-16; convención «Rutas» |
| Pantalla inicial y navegación por rol, «Sin permiso» | `GET /api/auth/me` con `roles`; `403` en la api (AD-14) |
| «Usuario o contraseña incorrectos.» | `401 invalid_credentials` |
| Petición: agente, sesión, objetivo, herramienta, servidor, argumentos ocultos, política, veredicto, tiempo restante, orden por caducidad | `HeldCall` y `GET /api/calls?status=pending` (AD-11) |
| «Resueltas» de los últimos 10 min y la de `?call={id}` | `?status=resolved&since=` y `GET /api/calls/{id}` |
| Rechazo con o sin motivo; aprobar para la sesión | `reject { reason? }`, `approve { sessionGrant }`, AD-4 |
| Notificación «Llamada retenida: {herramienta}» / «{agente} · {veredicto}» | `callHeld` con `HeldCall` |
| «● En vivo» / «● Reconectando» y recarga al reconectar | SignalR y AD-2 |
| Resumen «75 % · 3 de 4 llamadas retenidas» | `callCount`, `heldCount`, `humanApprovalRate` |
| Línea de tiempo: objetivo y cambios, Política, Decisión (quién, cuándo, motivo, permiso), Resultado con «Error de herramienta» | `session_events` (`GoalDeclared`, `PolicyApplied`, `CallApproved`/`CallRejected` con `actor` y `occurredAt`, `ToolResponded`, `ErrorReturned`) agrupados por `toolCallId` |
| «Propuesta» / «Manual» y recálculo al cambiar la clasificación | `policySource`, AD-7, `PUT …/classification` devuelve la `Tool` |
| «Credencial guardada» | `Server.hasCredential` (AD-10) |
| Alta atómica y «conserva lo escrito salvo la credencial» | AD-10; lo segundo es del panel |
| Espera máxima de 1 a 30, solo para las nuevas | `PUT /api/settings`, `400 max_wait_out_of_range`, AD-5 |
| Pregunta abierta 1 (texto de los errores al agente) | Tabla de `docs/api.md`, en `Domain` |
| Pregunta abierta 2 (veredicto sin objetivo) | AD-8: `Unavailable` con «Sin objetivo declarado» (ver H3 para su registro) |
