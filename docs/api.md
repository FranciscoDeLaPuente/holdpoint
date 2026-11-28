# API

Contratos entre las piezas de Holdpoint para el MVP. Los tres endpoints principales, uno por cada historia del núcleo, están también en formato OpenAPI 3.1 en [openapi.yaml](openapi.yaml). El código es la fuente de verdad del contrato (AD-20): desde la entrega 2, `openapi.yaml` lo genera la api, y la parte REST de este documento se reduce a la lista de rutas y roles. Las reglas están en el [documento de arquitectura](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md) y el modelo, en [modelo-datos.md](modelo-datos.md).

| Superficie | Quién la usa | Puerto | Autenticación |
| --- | --- | --- | --- |
| [MCP de la gateway](#mcp-de-la-gateway) | Agentes | `gateway:8080/mcp`, publicado | `Authorization: Bearer` (AD-14) |
| [API REST del panel](#api-rest-del-panel) | Panel | `panel:8081/api`, publicado (nginx → api) | Cookie y rol |
| [Tiempo real](#tiempo-real) | Panel | `panel:8081/hubs/panel` | La misma cookie |
| [Internas](#internas) | api → gateway, gateway → supervisor | `gateway:8090`, `supervisor`, solo en la red interna | `X-Holdpoint-Service-Key` |

Convenciones:
- JSON en camelCase.
- **Enumerados como números**, con el valor que declara [Enumerados](modelo-datos.md#enumerados) y que define `Holdpoint.Domain` (AD-9). Gateway, api y supervisor usan esa biblioteca, y el panel, su fichero generado `enums.ts`. En este documento se escribe el nombre del enumerado y, si hace falta, el valor: `verdict: Verdict` o `status=1` (`Pending`).
- Fechas en ISO 8601 UTC.
- Errores con `ProblemDetails` (RFC 9457): `{ type, title, status, detail, code, codeDesc }`, más `reason` y `reasonDesc` en los fallos de conexión. `code` y `reason` son números y `codeDesc` y `reasonDesc` su texto declarado ([Códigos de error](#códigos-de-error)). El panel traduce por el número; `detail` es solo para diagnóstico.

  ```json
  { "type": "about:blank", "title": "No se pudo conectar con el servidor", "status": 422,
    "code": 2, "codeDesc": "server_unreachable", "reason": 1, "reasonDesc": "timeout",
    "detail": "Timeout after 30 s connecting to http://sample-server:8080/mcp" }
  ```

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

### Métodos MCP

La política solo se aplica a `tools/call` de las herramientas de los servidores (AD-7). Los demás métodos los responde la gateway sin reenviarlos al servidor.

| Método | Qué hace la gateway | ¿Pasa por el motor? |
| --- | --- | --- |
| `initialize` | Responde ella misma, tras validar el `Bearer` (AD-14). Solo declara la capacidad `tools` | No |
| `ping` | Responde ella misma | No |
| `tools/list` | Responde desde la base de datos: las herramientas activas, `declare_goal` y el argumento `holdpoint_session`. No filtra por política | No |
| `tools/call` de `declare_goal` | La atiende ella misma ([`declare_goal`](#declare_goal)) | No |
| `tools/call` de una herramienta de un servidor | Motor de decisión (FR-11) y, si procede, reenvío | **Sí** |
| `notifications/cancelled` | Pasa la llamada retenida a `CancelledByAgent` (AD-5) | No |
| `resources/*`, `prompts/*`, `completion/complete` y cualquier otro | No los declara: responde «método no encontrado» (`-32601`). Fuera del alcance del MVP | No |

Hacia los servidores MCP, la gateway actúa como cliente con dos reglas:
- **No declara capacidades de cliente** (`sampling`, `elicitation`, `roots`). Si un servidor las pide, recibe «método no encontrado». Así un servidor no puede pedir al agente que genere texto o pregunte al usuario saltándose la política.
- **Ignora `notifications/tools/list_changed`.** Las herramientas solo se releen cuando lo pide el administrador (FR-5).

### `declare_goal`

| | |
| --- | --- |
| Descripción (en español, para el modelo) | «Declara la tarea de esta sesión. Llámala antes que cualquier otra herramienta y pasa el identificador que devuelve en `holdpoint_session` en todas las llamadas siguientes. Si la tarea cambia, vuelve a llamarla con el mismo identificador.» |
| Entrada | `{ "goal": string, "holdpoint_session"?: string }` |
| Salida | Texto: «Objetivo registrado. Identificador de sesión: {id}» |
| Efecto | Sin identificador, o con uno que no es válido: crea una sesión `Declared`. Con un identificador válido del mismo agente: cambia `current_goal`. En los dos casos inserta `GoalDeclared` (FR-9) |

Una llamada sin `holdpoint_session` válido va a la sesión implícita del agente, que no tiene objetivo (AD-6).

### Errores al agente (FR-12)

`CallToolResult` con `isError: true` y uno de estos textos, definidos en `Holdpoint.Domain` (AD-9). El agente solo recibe el texto; el `code` se guarda en el evento `ErrorReturned`. El panel muestra el mismo texto.

| `code` | `codeDesc` | Texto |
| --- | --- | --- |
| 14 | `blocked_by_policy` | «Bloqueada por política: la herramienta {tool} está bloqueada.» |
| 15 | `rejected` | «Rechazada por {user}: {reason}» |
| 16 | `rejected_no_reason` | «Rechazada por {user}: un responsable rechazó la llamada.» |
| 17 | `expired` | «Caducada: nadie decidió en {maxWait}.» |
| 18 | `server_unavailable` | «Servidor no disponible: no se pudo llegar a {server}.» |

`CancelledByAgent` y `NotDelivered` no tienen texto, porque el agente ya no espera.

### Progreso durante la espera (AD-5, AD-17)

`notifications/progress` cada 10 s, con el `progressToken` del cliente, desde que se retiene la llamada hasta que el agente recibe el resultado. El `message` va en español, por ejemplo «Esperando aprobación de un responsable. Quedan 4:12.» o «Aprobada. Ejecutando la herramienta.».

## API REST del panel

El rol que exige cada operación sale de FR-2. Las respuestas `401` (sin sesión) y `403` (sin el rol) se omiten en las tablas.

### Autenticación

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `POST /api/auth/login` | Ninguno | `{ username, password }` → `200 { username, roles: [Role] }` y la cookie. `401 invalid_credentials` |
| `POST /api/auth/logout` | Cualquiera | → `204` |
| `GET /api/auth/me` | Cualquiera | → `{ username, roles: [Role] }` |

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

`Tool = { id, name, description, classification: Classification, classificationSource: ClassificationSource, policy: Policy, policySource: PolicySource }`.

`reason` toma un valor de `ConnectionFailureReason` ([Códigos de error](#códigos-de-error)).

### Ajustes

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/settings` | Admin o Approver | → `{ maxWaitMinutes }` (la Bandeja muestra «caducan a los 5 min») |
| `PUT /api/settings` | Admin | `{ maxWaitMinutes }` (de 1 a 30) → `200`. `400 max_wait_out_of_range` |

### Llamadas retenidas (Bandeja)

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/calls?status=1` (`Pending`) | Approver | → `{ serverTime, items: [HeldCall] }`, primero la que caduca antes |
| `GET /api/calls?resolvedSince={iso}` | Approver | → `{ serverTime, items: [HeldCall] }` resueltas (cualquier estado distinto de `Pending`) desde esa fecha (la UX pide los últimos 10 min) |
| `GET /api/calls/{id}` | Approver | → `{ serverTime, item: HeldCall }`, aunque esté resuelta (para `?call={id}`). `404 call_not_found` |
| `POST /api/calls/{id}/approve` | Approver | `{ sessionGrant: bool }` → `200 { serverTime, item: HeldCall }`. Si no aplica (AD-4): `409 already_resolved`, con `item` en su estado real (`HeldCallStatus` 2 a 5) y `decidedBy` |
| `POST /api/calls/{id}/reject` | Approver | `{ reason?: string }` → igual que `approve` |

`HeldCall` tiene estos campos:
- **Contexto:** `id`, `sessionId`, `agentName`, `goal` (el `goal_applied`), `tool` y `server`.
- **Argumentos:** `arguments`, ya ocultos (AD-11).
- **Evaluación:** `policy: Policy` y `verdict: { value: Verdict, explanation }`.
- **Estado y plazos:** `status: HeldCallStatus`, `heldAt` y `expiresAt`.
- **Decisión:** `decidedBy`, `decidedAt`, `rejectionReason` y `sessionGrant`.

`serverTime` permite calcular la cuenta atrás sin depender del reloj del navegador (AD-18).

### Sesiones

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/sessions` | Auditor o Approver | → `[SessionSummary]`, primero la más reciente (FR-22) |
| `GET /api/sessions/{id}` | Auditor o Approver | → `SessionSummary`. `404 session_not_found` |
| `GET /api/sessions/{id}/events` | Auditor o Approver | → `[{ seq, toolCallId, type: SessionEventType, actor, payload, occurredAt }]`, en orden de `seq` (FR-23) |

`SessionSummary = { id, kind: SessionKind, agentName, goal, startedAt, lastActivityAt, isActive, callCount, heldCount, humanApprovalRate }`. `isActive` alimenta la etiqueta «En curso», y `heldCount`/`callCount` el texto «n de m llamadas retenidas».

### Códigos de error

Siguen el modelo de HTTP: un número estable (`code`) y su texto declarado (`codeDesc`), como el código de estado y su frase. Los dos son enumerados de `Holdpoint.Domain` (AD-9): `ErrorCode` y `ConnectionFailureReason`. El panel traduce por el número; `codeDesc` y `reasonDesc` hacen legibles los logs y las respuestas. En las tablas de este documento los errores se citan por su `codeDesc`.

**`ErrorCode`.** Del 1 al 13 y el 19, los de la API REST; del 14 al 18, los que recibe el agente por MCP (FR-12). Los valores nuevos se añaden al final, sin reordenar.

| `code` | Nombre en `Domain` | `codeDesc` | HTTP | Cuándo |
| --- | --- | --- | --- | --- |
| 1 | `InvalidCredentials` | `invalid_credentials` | 401 | Usuario o contraseña incorrectos |
| 2 | `ServerUnreachable` | `server_unreachable` | 422 | La gateway no pudo conectar con el servidor; con `reason` |
| 3 | `NotAnMcpServer` | `not_an_mcp_server` | 422 | El servidor responde, pero no como servidor MCP; con `reason` |
| 4 | `ServerNameTaken` | `server_name_taken` | 409 | Ya hay un servidor con ese nombre (sin distinguir mayúsculas ni acentos) |
| 5 | `ToolConflict` | `tool_conflict` | 409 | Una herramienta repite un nombre ya ofrecido o reservado (AD-19) |
| 6 | `ServerNotFound` | `server_not_found` | 404 |  |
| 7 | `ToolNotFound` | `tool_not_found` | 404 |  |
| 8 | `CallNotFound` | `call_not_found` | 404 |  |
| 9 | `SessionNotFound` | `session_not_found` | 404 |  |
| 10 | `MaxWaitOutOfRange` | `max_wait_out_of_range` | 400 | La espera máxima no está entre 1 y 30 |
| 11 | `AlreadyResolved` | `already_resolved` | 409 | La llamada ya no está pendiente (AD-4) |
| 12 | `Forbidden` | `forbidden` | 403 | El usuario no tiene el rol |
| 13 | `Unauthenticated` | `unauthenticated` | 401 | No hay sesión en el panel |
| 14 | `BlockedByPolicy` | `blocked_by_policy` | MCP | Al agente |
| 15 | `Rejected` | `rejected` | MCP | Al agente |
| 16 | `RejectedNoReason` | `rejected_no_reason` | MCP | Al agente |
| 17 | `Expired` | `expired` | MCP | Al agente |
| 18 | `ServerUnavailable` | `server_unavailable` | MCP | Al agente |
| 19 | `InvalidRequest` | `invalid_request` | 400 | El cuerpo de la petición no es válido: falta un campo o tiene un tipo incorrecto |

**`ConnectionFailureReason`.** Acompaña a `server_unreachable` y `not_an_mcp_server`.

| `reason` | Nombre en `Domain` | `reasonDesc` | Cuándo lo pone la gateway |
| --- | --- | --- | --- |
| 1 | `Timeout` | `timeout` | No responde dentro del plazo |
| 2 | `ConnectionRefused` | `connection_refused` | El puerto rechaza la conexión |
| 3 | `DnsFailure` | `dns_failure` | El nombre no resuelve |
| 4 | `TlsFailure` | `tls_failure` | Falla el certificado o el TLS |
| 5 | `Unauthorized` | `unauthorized` | El servidor responde 401 o 403: la credencial no vale |
| 6 | `HttpError` | `http_error` | Cualquier otra respuesta HTTP que no sea 2xx |
| 7 | `Protocol` | `protocol` | Responde, pero no como servidor MCP: falla `initialize` o el JSON-RPC no es válido |
| 8 | `Other` | `other` | Cualquier otro fallo no previsto; el detalle va en `detail` y en el log |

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

Los usuarios con rol Approver entran en `approvers` al conectar. Al reconectar, el panel vuelve a llamar a `JoinSession` y recarga por REST lo que muestra (AD-2). Mientras la Bandeja está abierta, el panel vuelve a pedir `GET /api/calls?status=1` cada 15 s, por si se perdió un aviso (AD-2). El panel nunca cambia una petición de un estado final a otro distinto.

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
| `POST /verdicts` | `{ goal, tool: { name, description }, arguments }` → `{ verdict: Verdict, explanation }`, con `verdict` 1 (`Fits`) o 2 (`DoesNotFit`) |

- **Argumentos.** `goal` es el `goal_applied` y `arguments` llega ya oculto (AD-11).
- **Explicación.** En español, de una o dos frases y 300 caracteres como máximo.
- **Tiempo máximo.** La gateway espera 30 s como máximo (configurable). Si falla o se agota, el veredicto es `Unavailable` (AD-8).
- **Modo simulado.** Reglas deterministas de su configuración: herramienta + patrón sobre el objetivo → veredicto.
