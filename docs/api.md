# API

Contratos entre las piezas de Holdpoint para el MVP. Los tres endpoints principales, uno por historia: la 1, la 3 y la 5, están también en formato OpenAPI 3.1 en [openapi.yaml](openapi.yaml), y su objetivo, en [openapi-objetivo.yaml](openapi-objetivo.yaml), que se conserva cuando el bff empieza a generar `openapi.yaml` (historia 0.5). El código es la fuente de verdad del contrato (AD-20): desde la entrega 2, `openapi.yaml` lo genera el bff, y la parte REST de este documento se reduce a la lista de rutas y roles. Las reglas están en el [documento de arquitectura](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md) y el modelo, en [modelo-datos.md](modelo-datos.md).

| Superficie | Quién la usa | Puerto | Autenticación |
| --- | --- | --- | --- |
| [MCP de la gateway](#mcp-de-la-gateway) | Agentes | `gateway:8080/mcp`, publicado | `Authorization: Bearer` (AD-14) |
| [API REST del panel](#api-rest-del-panel) | Panel | `panel:8081/api`, publicado (nginx → bff) | Cookie y rol |
| [Tiempo real](#tiempo-real) | Panel | `panel:8081/hubs/panel` | La misma cookie |
| [Internas](#internas) | bff → gateway, gateway → supervisor | `gateway:8090`, `supervisor`, solo en la red interna | `X-Holdpoint-Service-Key` |

Convenciones:
- JSON en camelCase. Los identificadores van en singular (`sessionId`, `toolCallId`), aunque las columnas sean `sessions_id` y `tool_calls_id`.
- **Enumerados como números**, con el valor que declara [Enumerados](modelo-datos.md#enumerados) y que define `Holdpoint.Domain` (AD-9). Gateway, bff y supervisor usan esa biblioteca, y el panel, su fichero generado `enums.ts`. En este documento se escribe el nombre del enumerado y, si hace falta, el valor: `verdict: Verdict` o `status=1` (`Pending`).
- Fechas en ISO 8601 UTC.
- Errores con `ProblemDetails` (RFC 9457): `{ type, title, status, detail, code, codeDesc }`, más `reason` y `reasonDesc` en los fallos de conexión. `code` y `reason` son números y `codeDesc` y `reasonDesc` su texto declarado ([Códigos de error](#códigos-de-error)). El panel traduce por el número; `detail` es solo para diagnóstico.

  ```json
  { "type": "about:blank", "title": "Could not connect to the server", "status": 422,
    "code": 2, "codeDesc": "server_unreachable", "reason": 1, "reasonDesc": "timeout",
    "detail": "Timeout after 10 s connecting to http://sample-server:8080/mcp" }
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
| `tools/call` de una herramienta desconocida o no activa | Error JSON-RPC `-32602` «Herramienta desconocida». No crea fila en `tool_calls` ni evento | No |
| `notifications/cancelled` | Pasa la llamada retenida a `CancelledByAgent` (AD-5) | No |
| `resources/*`, `prompts/*`, `completion/complete` y cualquier otro | No los declara: responde «método no encontrado» (`-32601`). Fuera del alcance del MVP | No |

Hacia los servidores MCP, la gateway actúa como cliente. Envía la credencial como `Authorization: Bearer <credencial>` (sin credencial, no envía la cabecera), y en el alta y la relectura espera la conexión 10 s como máximo (`HP_GATEWAY_CONNECT_TIMEOUT_SECONDS`). Además sigue dos reglas:
- **No declara capacidades de cliente** (`sampling`, `elicitation`, `roots`). Si un servidor las pide, recibe «método no encontrado». Así un servidor no puede pedir al agente que genere texto o pregunte al usuario saltándose la política.
- **Ignora `notifications/tools/list_changed`.** Las herramientas solo se releen cuando lo pide el administrador (FR-5).

### `declare_goal`

| | |
| --- | --- |
| Descripción (en español, para el modelo) | «Declara la tarea de esta sesión. Llámala antes que cualquier otra herramienta y pasa el identificador que devuelve en `holdpoint_session` en todas las llamadas siguientes. Si la tarea cambia, vuelve a llamarla con el mismo identificador.» |
| Entrada | `{ "goal": string, "holdpoint_session"?: string }` |
| Salida | Texto: «Objetivo registrado. Identificador de sesión: {id}» |
| Efecto | Solo acepta como `holdpoint_session` el identificador de una sesión `Declared` del mismo agente: entonces cambia `current_goal`. Sin identificador o con cualquier otro: crea una sesión `Declared` nueva. En los dos casos inserta `GoalDeclared` (FR-9) y actualiza `last_activity_at` |
| Validación | `goal` de 1 a 1000 caracteres, no vacío ni solo con espacios. Si no, error JSON-RPC `-32602` |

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
| 21 | `server_http_error` | «Error del servidor: {server} respondió con HTTP {status}.» |

`CancelledByAgent` y `NotDelivered` no tienen texto, porque el agente ya no espera.

### Progreso durante la espera (AD-5, AD-17)

`notifications/progress` cada 10 s, con el `progressToken` del cliente, desde que llega la llamada hasta que el agente recibe el resultado, también si no se retiene. El `message` va en español, por ejemplo «Esperando aprobación de un responsable. Quedan 4:12.» o «Aprobada. Ejecutando la herramienta.».

## API REST del panel

El rol que exige cada operación sale de FR-2. Las respuestas `401` (sin sesión) y `403` (sin el rol) se omiten en las tablas.

### Autenticación

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `POST /api/auth/login` | Ninguno | `{ username, password }` → `200 { username, displayName, roles: [Role] }` y la cookie. `400 invalid_request`; `401 invalid_credentials` |
| `POST /api/auth/logout` | Cualquiera | → `204` |
| `GET /api/auth/me` | Cualquiera | → `{ username, displayName, roles: [Role] }` |

Los usuarios vienen de la configuración (AD-14); los de prueba, de `.env.example` (`HP_USERS__n__NAME`, `__DISPLAY_NAME`, `__PASSWORD` y `__ROLES`), y el bff calcula el hash al arrancar. `username` solo sirve para entrar. Lo que el panel muestra y lo que se guarda como autor (`decidedBy`, `actor` y las columnas `*_by`) es el `displayName` en el momento del hecho. Los `displayName` son únicos en la configuración.

### Servidores y herramientas

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/servers` | Admin | → `[{ id, name, url, toolCount, toolsReadAt }]` (`toolCount` cuenta solo las herramientas activas) |
| `POST /api/servers` | Admin | `{ name, url, credential? }` → `201 Server`. Sin `credential`, o con `null`, el servidor se registra sin credencial; vacía no vale. Errores: `400 invalid_request`; `422 server_unreachable` o `not_an_mcp_server`, con `reason`, o `422 server_credential_rejected`; `409 server_name_taken` o `tool_conflict`; `503 gateway_unavailable`. Si falla, no se guarda nada (FR-3) |
| `GET /api/servers/{id}` | Admin | → `Server`. `404 server_not_found` |
| `POST /api/servers/{id}/refresh` | Admin | → `{ added: [name], retired: [name], changed: [name], server: Server }`. Errores: `404 server_not_found`; `422 server_unreachable` o `not_an_mcp_server`, con `reason`, o `422 server_credential_rejected`; `409 tool_conflict`; `503 gateway_unavailable` (FR-5) |
| `PUT /api/tools/{id}/classification` | Admin | `{ classification }`, obligatorio → `Tool` (FR-8). `400 invalid_request`; `404 tool_not_found`, también si la herramienta está retirada |
| `PUT /api/tools/{id}/policy` | Admin | `{ policy }`, obligatorio → `Tool` (FR-6). `400 invalid_request`; `404 tool_not_found`, también si la herramienta está retirada |

Ninguno de los dos admite `null`: en el MVP, una política o una clasificación manual no vuelve a «Propuesta» ni a la derivada.

`Server = { id, name, url, hasCredential: boolean, toolsReadAt, tools: [Tool] }`, solo con las herramientas activas. La credencial nunca se devuelve (AD-10).

`Tool = { id, name, description, classification: Classification, classificationSource: ClassificationSource, policy: Policy, policySource: PolicySource }`.

En `refresh`, `added` incluye las herramientas retiradas que reaparecen, y `changed`, las que cambiaron de clasificación derivada. Las reglas de la relectura están en [`tools`](modelo-datos.md#tools).

Longitudes máximas, que valida el bff: `name` 100 caracteres, `url` 2048 y `credential` 4096.

`reason` toma un valor de `ConnectionFailureReason` ([Códigos de error](#códigos-de-error)).

### Ajustes

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/settings` | Admin o Approver | → `{ maxWaitMinutes }` (la Bandeja muestra «caducan a los 5 min») |
| `PUT /api/settings` | Admin | `{ maxWaitMinutes }` (de 1 a 30) → `200 { maxWaitMinutes }`. `400 max_wait_out_of_range` |

### Llamadas retenidas (Bandeja)

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/calls?status=1` (`Pending`) | Approver | → `{ serverTime, items: [HeldCall] }`, primero la que caduca antes. Exige exactamente uno de los dos parámetros, `status=1` o `resolvedSince`; cualquier otra combinación da `400 invalid_request` |
| `GET /api/calls?resolvedSince={iso}` | Approver | → `{ serverTime, items: [HeldCall] }` resueltas (cualquier estado distinto de `Pending`) con `decided_at` desde esa fecha, primero la última resuelta (la UX pide los últimos 10 min) |
| `GET /api/calls/{id}` | Approver | → `{ serverTime, item: HeldCall }`, aunque esté resuelta (para `?call={id}`). `404 call_not_found` |
| `POST /api/calls/{id}/approve` | Approver | `{ sessionGrant: bool }` → `200 { serverTime, item: HeldCall }`. `400 invalid_request`. Si no aplica (AD-4): `409 already_resolved`, con `serverTime` e `item` en su estado real. Puede ser `Pending` (1) si el plazo o el arrendamiento ya vencieron y la gateway aún no lo ha anotado; el panel lo muestra como «Caducando…». `decidedBy` solo tiene valor en `Approved` (2) y `Rejected` (3) |
| `POST /api/calls/{id}/reject` | Approver | `{ reason?: string }` (500 caracteres como máximo) → igual que `approve`, con los mismos errores. Un `reason` vacío o solo con espacios se guarda como `NULL`, y el agente recibe el `code` 16 |

`HeldCall` tiene estos campos:
- **Contexto:** `id`, `sessionId`, `agentName`, `goal` (el `goal_applied`), `tool` y `server`.
- **Argumentos:** `arguments`, ya ocultos (AD-11).
- **Evaluación:** `policy: Policy`, `sessionGrantApplied` (si se trató como permitida por un permiso de sesión, FR-15) y `verdict: { value: Verdict, explanation }`.
- **Estado y plazos:** `status: HeldCallStatus`, `heldAt` y `expiresAt`.
- **Decisión:** `decidedBy` (el `displayName`), `decidedAt`, `rejectionReason` y `sessionGrant`.

`serverTime` permite calcular la cuenta atrás sin depender del reloj del navegador (AD-18).

### Sesiones

| Método y ruta | Rol | Cuerpo → respuesta |
| --- | --- | --- |
| `GET /api/sessions` | Auditor o Approver | → `[SessionSummary]`, primero la de actividad más reciente (`lastActivityAt`), para que una sesión implícita en curso no quede abajo (FR-22). Sin paginación: el volumen de la demo no la necesita |
| `GET /api/sessions/{id}` | Auditor o Approver | → `SessionSummary`. `404 session_not_found` |
| `GET /api/sessions/{id}/events` | Auditor o Approver | → `[{ seq, toolCallId, type: SessionEventType, actor, payload, occurredAt }]`, en orden de `seq` (FR-23). Sin paginación: el volumen de la demo no la necesita. `404 session_not_found` |

`SessionSummary = { id, kind: SessionKind, agentName, goal, startedAt, lastActivityAt, isActive, callCount, heldCount, heldRate }`. `isActive` alimenta la etiqueta «En curso», y `heldCount`/`callCount` el texto «n de m llamadas retenidas». `heldRate` es un número entre 0 y 1; el panel lo redondea a un entero de porcentaje.

### Códigos de error

Siguen el modelo de HTTP: un número estable (`code`) y su texto declarado (`codeDesc`), como el código de estado y su frase. Los dos son enumerados de `Holdpoint.Domain` (AD-9): `ErrorCode` y `ConnectionFailureReason`. El panel traduce por el número; `codeDesc` y `reasonDesc` hacen legibles los logs y las respuestas. En las tablas de este documento los errores se citan por su `codeDesc`.

**`ErrorCode`.** Del 1 al 13, el 19, el 20 y el 22, los de la API REST; del 14 al 18 y el 21, los que recibe el agente por MCP (FR-12). Los valores nuevos se añaden al final, sin reordenar.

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
| 19 | `InvalidRequest` | `invalid_request` | 400 | La petición no es válida: falta un campo, tiene un tipo incorrecto, supera su longitud máxima o los parámetros no encajan |
| 20 | `GatewayUnavailable` | `gateway_unavailable` | 503 | El bff no llega a la gateway en el alta o la relectura de un servidor, o no responde en `HP_BFF_GATEWAY_TIMEOUT_SECONDS` (AD-10) |
| 21 | `ServerHttpError` | `server_http_error` | MCP | Al agente: el servidor respondió al reenvío con un HTTP que no es 2xx; el texto lleva el código (AD-17) |
| 22 | `ServerCredentialRejected` | `server_credential_rejected` | 422 | En el alta o la relectura, el servidor responde 401 o 403: no acepta la credencial, o la pide y no se indicó. También en la relectura, sin llegar a conectar, si la gateway no puede descifrar la credencial guardada (cambió `HP_GATEWAY_CREDENTIAL_KEY`). Sin `reason` |

**`ConnectionFailureReason`.** Acompaña a `server_unreachable` (`code` 2) con los motivos 1 a 5, 7 y 8, y a `not_an_mcp_server` (`code` 3) con el motivo 6.

| `reason` | Nombre en `Domain` | `reasonDesc` | Cuándo lo pone la gateway |
| --- | --- | --- | --- |
| 1 | `Timeout` | `timeout` | No responde dentro del plazo (`HP_GATEWAY_CONNECT_TIMEOUT_SECONDS`, 10 s) |
| 2 | `ConnectionRefused` | `connection_refused` | El puerto rechaza la conexión |
| 3 | `DnsFailure` | `dns_failure` | El nombre no resuelve |
| 4 | `TlsFailure` | `tls_failure` | Falla el certificado o el TLS |
| 5 | `HttpError` | `http_error` | Cualquier respuesta HTTP que no sea 2xx, salvo 401 y 403, que dan `server_credential_rejected` |
| 6 | `Protocol` | `protocol` | Responde, pero no como servidor MCP: falla `server/discover` o `initialize`, el JSON-RPC no es válido o declara herramientas con datos que no se pueden guardar |
| 7 | `Other` | `other` | Cualquier otro fallo no previsto; el detalle va en `detail` y en el log |
| 8 | `UnsupportedVersion` | `unsupported_version` | Habla MCP, pero no hay ninguna versión del protocolo común con la gateway |

## Tiempo real

Hub de SignalR `/hubs/panel`, con la misma cookie. El panel lo abre al entrar, sea cual sea la pantalla, porque el contador de pendientes y los avisos funcionan en todas. Con varias réplicas del bff, el backplane va en Redis.

| Servidor → cliente | Grupo | Datos | Cuándo |
| --- | --- | --- | --- |
| `callHeld` | `approvers` | `{ serverTime, item: HeldCall }` | Llega `holdpoint:calls:held` (FR-13: menos de 2 s) |
| `callResolved` | `approvers` | `{ serverTime, item: HeldCall }` | Llega `holdpoint:calls:resolved` |
| `sessionEvent` | `session:{id}` | Un evento, con la misma forma que un elemento de `GET /api/sessions/{id}/events`. Con `seq` el panel descarta duplicados | Llega `holdpoint:sessions:event` (para la Sesión «En curso») |

| Cliente → servidor | Rol | Efecto |
| --- | --- | --- |
| `JoinSession(sessionId)` / `LeaveSession(sessionId)` | Auditor o Approver | Entra en el grupo `session:{id}` o sale de él |

Puede conectar cualquier usuario autenticado. Solo los que tienen rol Approver entran en `approvers` al conectar. Al reconectar, el panel vuelve a llamar a `JoinSession` y recarga por REST lo que muestra (AD-2). Mientras la Bandeja está abierta, el panel vuelve a pedir `GET /api/calls?status=1` cada 15 s, por si se perdió un aviso (AD-2). El panel nunca cambia una petición de un estado final a otro distinto.

## Internas

Los mensajes de Redis y quién los publica están en AD-2. Todos llevan `{ "id": "<uuid>" }` y solo hacen de timbre.

### Gateway (para el bff), en `:8090`

El bff la llama en `HP_GATEWAY_INTERNAL_URL` y la espera `HP_BFF_GATEWAY_TIMEOUT_SECONDS` (30 s), más que el plazo de la gateway hacia el servidor (AD-10).

| Método y ruta | Cuerpo → respuesta |
| --- | --- |
| `POST /internal/servers` | `{ name, url, credential? }` → `201 { id }`. `422` con `code` y `reason` si no conecta o no es MCP, y `422 server_credential_rejected`, sin `reason`, si el servidor responde `401` o `403` a la credencial; `409 server_name_taken` o `tool_conflict` |
| `POST /internal/servers/{id}/refresh` | → `{ added: [name], retired: [name], changed: [name] }`. Los mismos errores, más `404 server_not_found` |

### Supervisor

| Método y ruta | Cuerpo → respuesta |
| --- | --- |
| `POST /verdicts` | `{ goal, tool: { name, description }, arguments }` → `{ verdict: Verdict, explanation }`, con `verdict` 1 (`Fits`) o 2 (`DoesNotFit`) |

- **Argumentos.** `goal` es el `goal_applied` y `arguments` llega ya oculto (AD-11).
- **Explicación.** En español, de una o dos frases y 300 caracteres como máximo.
- **Tiempo máximo.** La gateway espera 30 s como máximo (`HP_SUPERVISOR_TIMEOUT_SECONDS`). Si falla o se agota, el veredicto es `Unavailable` (AD-8).
- **`Unavailable` siempre lleva explicación.** La pone la gateway con un texto de `Holdpoint.Domain`:

  | Caso | `explanation` |
  | --- | --- |
  | Sesión sin objetivo: no se llama al supervisor | «Sin objetivo declarado» |
  | Se agota el tiempo máximo | «El supervisor no respondió a tiempo.» |
  | El supervisor falla | «El supervisor falló al evaluar la llamada.» |
- **Modo simulado.** Reglas deterministas de su configuración, en orden y gana la primera que coincide: herramienta, patrón sobre el objetivo y, opcionalmente, un argumento presente → veredicto y explicación. Sin regla que coincida, `DoesNotFit` con «Simulado: ninguna regla cubre esta llamada.» (arquitectura, Despliegue).
