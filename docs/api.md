# API

Contratos entre las piezas de Holdpoint para el MVP. Las reglas están en el [documento de arquitectura](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md) y el modelo, en [modelo-datos.md](modelo-datos.md).

| Superficie | Quién la usa | Puerto | Autenticación |
| --- | --- | --- | --- |
| [MCP de la gateway](#mcp-de-la-gateway) | Agentes | `gateway:8080/mcp`, publicado | `Authorization: Bearer` (AD-14) |
| [API REST del panel](#api-rest-del-panel) | Panel | `panel:8081/api`, publicado (nginx → api) | Cookie y rol |
| [Tiempo real](#tiempo-real) | Panel | `panel:8081/hubs/panel` | La misma cookie |
| [Internas](#internas) | api → gateway, gateway → supervisor | `gateway:8090`, `supervisor`, solo en la red interna | `X-Holdpoint-Service-Key` |

Convenciones:
- JSON en camelCase, con los enumerados también en camelCase (`requireApproval`, `doesNotFit`).
- Fechas en ISO 8601 UTC.
- Errores con `ProblemDetails` (RFC 9457): `{ type, title, status, detail, code }`, más `reason` en los fallos de conexión. El panel traduce `code` (y `reason`); `detail` es solo para diagnóstico.

## MCP de la gateway

Transporte Streamable HTTP sin estado, con la revisión 2026-07-28 de MCP (AD-6).

La gateway ofrece:
- **Las herramientas activas de todos los servidores registrados**, con su nombre, descripción y esquema. Las bloqueadas también aparecen, porque el bloqueo se aplica al llamarlas (FR-11).
- **Un argumento más en el esquema de cada una:**

  ```json
  "holdpoint_session": {
    "type": "string",
    "description": "Identificador de sesión que devolvió declare_goal. Inclúyelo en cada llamada."
  }
  ```

  La gateway lo retira antes de reenviar la llamada al servidor.
- **Su herramienta propia `declare_goal`.**

### `declare_goal`

| | |
| --- | --- |
| Descripción (en español, para el modelo) | «Declara la tarea de esta sesión. Llámala antes que cualquier otra herramienta y pasa el identificador que devuelve en `holdpoint_session` en todas las llamadas siguientes. Si la tarea cambia, vuelve a llamarla con el mismo identificador.» |
| Entrada | `{ "goal": string, "holdpoint_session"?: string }` |
| Salida | Texto: «Objetivo registrado. Identificador de sesión: {id}» |
| Efecto | Sin identificador, o con uno que no es válido: crea una sesión `Declared`. Con un identificador válido del mismo agente: cambia `current_goal`. En los dos casos inserta `GoalDeclared` (FR-9) |

Una llamada sin `holdpoint_session` válido va a la sesión implícita del agente, que no tiene objetivo (AD-6).

### Errores al agente (FR-12)

`CallToolResult` con `isError: true` y uno de estos textos, definidos en `Holdpoint.Domain` (AD-9). El panel muestra el mismo texto.

| `code` | Texto |
| --- | --- |
| `blocked_by_policy` | «Bloqueada por política: la herramienta {tool} está bloqueada.» |
| `rejected` | «Rechazada por {user}: {reason}» |
| `rejected_no_reason` | «Rechazada por {user}: un responsable rechazó la llamada.» |
| `expired` | «Caducada: nadie decidió en {maxWait}.» |
| `server_unavailable` | «Servidor no disponible: no se pudo llegar a {server}.» |

`CancelledByAgent` y `NotDelivered` no tienen texto, porque el agente ya no espera.

### Progreso durante la espera (AD-5, AD-17)

`notifications/progress` cada 10 s, con el `progressToken` del cliente, desde que se retiene la llamada hasta que el agente recibe el resultado. El `message` va en español, por ejemplo «Esperando aprobación de un responsable. Quedan 4:12.» o «Aprobada. Ejecutando la herramienta.».

## API REST del panel

El rol que exige cada operación sale de FR-2. Las respuestas `401` (sin sesión) y `403` (sin el rol) se omiten en las tablas.

### Autenticación

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `POST /api/auth/login` | Ninguno | `{ username, password }` → `200 { username, roles }` y la cookie. `401 invalid_credentials` |
| `POST /api/auth/logout` | Cualquiera | → `204` |
| `GET /api/auth/me` | Cualquiera | → `{ username, roles }` |

### Servidores y herramientas

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/servers` | Admin | → `[{ id, name, url, toolCount }]` (solo las herramientas activas) |
| `POST /api/servers` | Admin | `{ name, url, credential }` → `201 Server`. Errores: `422 server_unreachable` o `not_an_mcp_server`, con `reason`; `409 server_name_taken` o `tool_conflict`. Si falla, no se guarda nada (FR-3) |
| `GET /api/servers/{id}` | Admin | → `Server`. `404 server_not_found` |
| `POST /api/servers/{id}/refresh` | Admin | → `{ added: [name], retired: [name], server: Server }`. Errores: `422 server_unreachable` o `not_an_mcp_server`, con `reason`; `409 tool_conflict` (FR-5) |
| `PUT /api/tools/{id}/classification` | Admin | `{ classification }` → `Tool` (FR-8). `404 tool_not_found` |
| `PUT /api/tools/{id}/policy` | Admin | `{ policy }` → `Tool` (FR-6). `404 tool_not_found` |

`Server = { id, name, url, hasCredential: true, toolsReadAt, tools: [Tool] }`, solo con las herramientas activas. La credencial nunca se devuelve (AD-10).

`Tool = { id, name, description, classification, classificationSource: derived | manual, policy, policySource: proposed | manual }`.

`reason` toma uno de estos valores: `timeout`, `connection_refused`, `dns`, `tls`, `unauthorized` o `protocol`.

### Ajustes

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/settings` | Admin o Approver | → `{ maxWaitMinutes }` (la Bandeja muestra «caducan a los 5 min») |
| `PUT /api/settings` | Admin | `{ maxWaitMinutes }` (de 1 a 30) → `200`. `400 max_wait_out_of_range` |

### Llamadas retenidas (Bandeja)

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/calls?status=pending` | Approver | → `{ serverTime, items: [HeldCall] }`, primero la que caduca antes |
| `GET /api/calls?status=resolved&since={iso}` | Approver | → `{ serverTime, items: [HeldCall] }` resueltas desde esa fecha (la UX pide los últimos 10 min) |
| `GET /api/calls/{id}` | Approver | → `{ serverTime, item: HeldCall }`, aunque esté resuelta (para `?call={id}`). `404 call_not_found` |
| `POST /api/calls/{id}/approve` | Approver | `{ sessionGrant: bool }` → `200 { serverTime, item: HeldCall }`. Si no aplica (AD-4): `409 already_resolved`, con `item` en su estado real (`approved`, `rejected`, `expired` o `cancelledByAgent`) y `decidedBy` |
| `POST /api/calls/{id}/reject` | Approver | `{ reason?: string }` → igual que `approve` |

`HeldCall` tiene estos campos:
- **Contexto:** `id`, `sessionId`, `agentName`, `goal` (el `goal_applied`), `tool` y `server`.
- **Argumentos:** `arguments`, ya ocultos (AD-11).
- **Evaluación:** `policy` y `verdict: { value: fits | doesNotFit | unavailable, explanation }`.
- **Estado y plazos:** `status`, `heldAt` y `expiresAt`.
- **Decisión:** `decidedBy`, `decidedAt`, `rejectionReason` y `sessionGrant`.

`serverTime` permite calcular la cuenta atrás sin depender del reloj del navegador (AD-18).

### Sesiones

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/sessions` | Auditor o Approver | → `[SessionSummary]`, primero la más reciente (FR-22) |
| `GET /api/sessions/{id}` | Auditor o Approver | → `SessionSummary`. `404 session_not_found` |
| `GET /api/sessions/{id}/events` | Auditor o Approver | → `[{ seq, toolCallId, type, actor, payload, occurredAt }]`, en orden de `seq` (FR-23) |

`SessionSummary = { id, kind: declared | implicit, agentName, goal, startedAt, lastActivityAt, isActive, callCount, heldCount, humanApprovalRate }`. `isActive` alimenta la etiqueta «En curso», y `heldCount`/`callCount` el texto «n de m llamadas retenidas».

### Códigos de error

Lista cerrada de los `code` que el panel traduce:
- `invalid_credentials`
- `server_unreachable`, `not_an_mcp_server`, `server_name_taken`, `tool_conflict`
- `server_not_found`, `tool_not_found`, `call_not_found`, `session_not_found`
- `max_wait_out_of_range`
- `already_resolved`
- `forbidden`, `unauthenticated`

## Tiempo real

Hub de SignalR `/hubs/panel`, con la misma cookie. El panel lo abre al entrar, sea cual sea la pantalla, porque el contador de pendientes y los avisos funcionan en todas. Con varias réplicas de la api, el backplane va en Redis.

| Servidor → cliente | Grupo | Datos | Cuándo |
| --- | --- | --- | --- |
| `callHeld` | `approvers` | `{ serverTime, item: HeldCall }` | Llega `holdpoint:calls:held` (FR-13: menos de 2 s) |
| `callResolved` | `approvers` | `{ serverTime, item: HeldCall }` | Llega `holdpoint:calls:resolved` |
| `sessionEvent` | `session:{id}` | evento de sesión | Llega `holdpoint:sessions:event` (para la Sesión «En curso») |

| Cliente → servidor | Rol | Efecto |
| --- | --- | --- |
| `JoinSession(sessionId)` / `LeaveSession(sessionId)` | Auditor o Approver | Entra en el grupo `session:{id}` o sale de él |

Los usuarios con rol Approver entran en `approvers` al conectar. Al reconectar, el panel vuelve a llamar a `JoinSession` y recarga por REST lo que muestra (AD-2). Mientras la Bandeja está abierta, el panel vuelve a pedir `GET /api/calls?status=pending` cada 15 s, por si se perdió un aviso (AD-2). El panel nunca cambia una petición de un estado final a otro distinto.

## Internas

Los mensajes de Redis y quién los publica están en AD-2. Todos llevan `{ "id": "<uuid>" }` y solo hacen de timbre.

### Gateway (para la api), en `:8090`

| Método y ruta | Cuerpo → respuesta |
| --- | --- |
| `POST /internal/servers` | `{ name, url, credential }` → `201 { id }`. `422` con `code` y `reason` si no conecta o no es MCP; `409 server_name_taken` o `tool_conflict` |
| `POST /internal/servers/{id}/refresh` | → `{ added: [name], retired: [name] }`. Los mismos errores |

### Supervisor

| Método y ruta | Cuerpo → respuesta |
| --- | --- |
| `POST /verdicts` | `{ goal, tool: { name, description }, arguments }` → `{ verdict: fits \| doesNotFit, explanation }` |

- **Argumentos.** `goal` es el `goal_applied` y `arguments` llega ya oculto (AD-11).
- **Explicación.** En español, de una o dos frases y 300 caracteres como máximo.
- **Tiempo máximo.** La gateway espera 30 s como máximo (configurable). Si falla o se agota, el veredicto es `Unavailable` (AD-8).
- **Modo simulado.** Reglas deterministas de su configuración: herramienta + patrón sobre el objetivo → veredicto.
