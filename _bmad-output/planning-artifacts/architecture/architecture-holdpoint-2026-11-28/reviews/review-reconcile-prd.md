---
title: "Revisión: reconciliación de la arquitectura con el PRD"
created: 2026-11-28
reviewed:
  - ../ARCHITECTURE-SPINE.md
  - ../../../../../docs/modelo-datos.md
  - ../../../../../docs/api.md
inputs:
  - ../../../prds/prd-holdpoint-2026-11-26/prd.md
  - ../../../prds/prd-holdpoint-2026-11-26/addendum.md
  - ../../../briefs/brief-holdpoint-2026-11-26/addendum.md
  - ../../../../../docs/vision/vision-producto.md (Principios de diseño)
---

# Revisión: reconciliación de la arquitectura con el PRD

## Veredicto

La arquitectura cubre los 23 FR, los 5 NFR, las cuatro preguntas abiertas y casi todas las pistas de los anexos, y no contradice el alcance. Se han perdido por el camino algunos requisitos discretos: una regla de clasificación que, leída al pie de la letra, contradice FR-4; un caso límite de FR-14 y FR-17 (llamadas pendientes huérfanas y cancelación sin cerrar la conexión); una garantía de red que el principio 1 da por hecha; y las condiciones que hacen válidas SM-1 y SM-3. Ninguna corrección amplía el alcance: todas son una frase o una fila en el AD correspondiente.

Ya decidido y fuera de esta revisión: nombres del código y de las herramientas MCP en inglés, sesión por `Mcp-Session-Id`, camino de espera A, supervisor como servicio y despliegue de una réplica.

## Huecos importantes

### H-1. FR-4: falta la tabla de clasificación y AD-9 contradice el caso «sin anotar»

- **Requisito.** FR-4: `readOnlyHint: true` → solo lectura; `readOnlyHint: false` con `destructiveHint: false` explícito → normal; otras anotaciones → destructiva; **sin ninguna anotación → sin anotar**. El anexo del PRD pide además comprobar en la especificación de MCP la regla de `destructiveHint` antes de cerrar la arquitectura.
- **Dónde falla.** AD-9 dice «la clasificación a partir de las anotaciones, con los valores por defecto de MCP: `readOnlyHint=false` y `destructiveHint=true`». Aplicado tal cual, una herramienta sin anotaciones queda como destructiva, no como `Unannotated`. Tampoco se dice qué pasa si `readOnlyHint` falta pero `destructiveHint: false` sí viene, ni si un objeto `annotations` con solo `title` o `idempotentHint` cuenta como «sin anotar». La comprobación contra la especificación no consta como hecha. `docs/modelo-datos.md` (`tools.derived_classification`) remite a `Domain` sin dar la regla.
- **Corrección.** Añadir a AD-9 (o a `modelo-datos.md`, `tools`) la tabla de verdad, evaluada en este orden:
  1. Sin `readOnlyHint` ni `destructiveHint` (falte el objeto o traiga solo otras pistas) → `Unannotated`.
  2. `readOnlyHint: true` → `ReadOnly` (se ignora `destructiveHint`).
  3. `destructiveHint: false` explícito (con `readOnlyHint` falso o ausente) → `Normal`.
  4. Resto → `Destructive`.

  Y anotar que la regla por defecto se ha comprobado en la especificación de MCP (`ToolAnnotations`: `destructiveHint` vale `true` por defecto y solo tiene sentido con `readOnlyHint: false`), con la revisión consultada.

### H-2. FR-14 y FR-17: llamadas pendientes huérfanas y cancelación sin desconexión

- **Requisito.** FR-14: «al aprobar, la llamada llega al servidor y el agente recibe su resultado». FR-17: si el agente abandona la espera, la llamada pasa a cancelada y ya no se puede aprobar. Anexo del brief: «la cancelación del agente se propaga hasta el servidor» y «la llamada en segundo plano no sobrevive al cierre de la sesión». Anexo del PRD: a partir de 120 s Claude Code interactivo pasa la llamada a segundo plano, y conviene comprobarlo en la demo.
- **Dónde falla.**
  - AD-1 deja la espera en memoria y AD-5 solo prevé, al arrancar, un barrido de las `Pending` **vencidas**. Si la gateway se reinicia (o muere la conexión sin que el código lo detecte), las llamadas pendientes siguen en la Bandeja hasta su `expires_at`. Un responsable puede aprobarlas, la api escribe `Approved` y nadie las reenvía: FR-14 no se cumple y el registro muestra una aprobación sin `ToolResponded`.
  - AD-5 solo detecta la cancelación «si el agente corta la conexión». En Streamable HTTP, Claude Code cancela con `notifications/cancelled` (Esc) sin cerrar la conexión, que es justo lo que validó la prueba de concepto.
  - El paso a segundo plano a los 120 s no aparece ni en AD-5 ni en Deferred.
- **Corrección.**
  - AD-5, «Cancelación»: la espera se ata al `CancellationToken` de la petición `tools/call`, que cubre `notifications/cancelled` y la desconexión. Si se cancela después de reenviar, el token se propaga al `McpClient` del servidor.
  - AD-5, «Barrido al arrancar»: las `Pending` de la instancia que arranca pasan a `CancelledByAgent`, sea cual sea su `expires_at`, porque su espera ya no existe. Con una réplica son todas; para no romper la regla de varias réplicas basta una columna `held_calls.gateway_instance` (o equivalente) que diga de qué instancia es cada espera.
  - Deferred, fila «Pendiente de revalidar»: añadir el paso a segundo plano de Claude Code a los 120 s y que, si se cierra la sesión del agente, la llamada acabe en `CancelledByAgent`.

### H-3. Principio 1 y NFR-2: nada garantiza que `/internal` no quede publicado

- **Requisito.** Principio 1 de la visión: la pasarela es la única con llaves. NFR-2: las credenciales de los servidores no salen de la pasarela. AD-14: la clave de servicio se usa «solo dentro de la red interna».
- **Dónde falla.** AD-15 publica `gateway:8080` para `/mcp`, y `docs/api.md` define `POST /internal/servers` (que recibe la credencial) y `/internal/servers/{id}/refresh` en la misma gateway, sin decir en qué puerto escuchan. Si comparten el Kestrel de `:8080`, `/internal` es accesible desde fuera y la única barrera es una cabecera estática; el «solo dentro de la red interna» no lo garantiza la red, en contra de lo que dice el título de AD-15.
- **Corrección.** En AD-15: la gateway escucha en dos puertos; `/mcp` solo en `8080` (publicado) y `/internal/*` solo en un segundo puerto (por ejemplo `8090`) sin publicar, atado a la red `internal`. Las rutas `/internal` se mapean con `RequireHost("*:8090")` o equivalente. Una línea en `docs/api.md`, sección Internas.

### H-4. FR-5 (varios servidores) y FR-9: choque de nombres de herramientas

- **Requisito.** FR-5: «el MVP admite varios [servidores], pero solo se prueba con el de ejemplo». FR-9: `declare_goal` aparece «junto a las de los servidores».
- **Dónde falla.** `docs/api.md` dice que la gateway ofrece las herramientas de todos los servidores «con su nombre … tal cual». Si dos servidores declaran una herramienta con el mismo nombre, o uno declara `declare_goal`, la lista que ve el agente tiene duplicados y la gateway no sabe a qué servidor reenviar. `tools` solo es única por (`server_id`, `name`).
- **Corrección.** La más ligera, sin prefijos que cambien los nombres de la demo: el alta y la relectura (AD-10) fallan con `409 tool_name_conflict`, y no se guarda nada, si una herramienta coincide con una activa de otro servidor o con `declare_goal`. Una fila en `docs/api.md` (`POST /api/servers` y `/refresh`) y una frase en AD-10.

### H-5. SM-1 y SM-3: las pruebas no fijan lo que las hace válidas

- **Requisito.** SM-1: el agente con guion fijo recibe el resultado tras una aprobación **pasados más de 60 s** (el límite de Claude Code). SM-3 y SM-C1: con el modelo de Ollama, no en modo simulado; al menos 10 llamadas contrarias, ≥ 90 % y < 20 % de falsas alarmas. Pregunta abierta 3: unos 20 pares «objetivo + llamada».
- **Dónde falla.**
  - `tests/Holdpoint.E2E/` cubre SM-1, pero nada dice que el cliente de guion fijo deba enviar `progressToken` y cortar a los 60 s si no recibe progreso, como Claude Code. Un cliente sin límite pasa SM-1 aunque el progreso no funcione, y es precisamente lo que AD-5 debe demostrar.
  - `tests/supervisor-cases/` existe, pero no se dice quién lo ejecuta ni dónde. La integración continua (principio 8) no tiene Ollama y el modo por defecto es `Simulated`, así que SM-3 podría «pasar» con veredictos simulados.
- **Corrección.** En la convención «Pruebas» o en el árbol del repositorio:
  - E2E: el cliente de guion fijo envía `progressToken`, aplica un límite de 60 s que el progreso reinicia y aprueba a los 70 s o más.
  - SM-3/SM-C1: se ejecutan a mano contra `docker compose --profile ollama` con el supervisor en modo `Ollama`, fuera de la integración continua; el conjunto tiene unos 20 pares, al menos 10 contrarios; el resultado se anota en la entrega.

### H-6. FR-13, FR-15 y FR-23: dos ambigüedades del motor que cambian el comportamiento

- **FR-15 con herramienta de solo lectura.** FR-15: con permiso de sesión, «el supervisor las sigue evaluando». AD-7, paso 2: «solo lectura con permitir (sin supervisor)», y el paso 4 trata el permiso de sesión como permitir. Con una herramienta de solo lectura en `RequireApproval` y un permiso de sesión, una implementación puede saltarse el supervisor en el paso 2. **Corrección:** en AD-7, «en el paso 2 solo cuenta la política efectiva; el permiso de sesión entra en el paso 4».
- **Objetivo con el que se evaluó la llamada.** FR-13 pide el objetivo en la Bandeja y FR-23 lo que dijo el supervisor. `tool_calls` no guarda el objetivo usado y `HeldCall.goal` sale, se supone, de `sessions.current_goal`. Si el agente vuelve a declarar el objetivo (FR-9) con una llamada retenida, por ejemplo desde una llamada en paralelo, la Bandeja muestra un veredicto junto a un objetivo que no es el evaluado. **Corrección:** columna `tool_calls.goal_applied` (o `goal` en el `payload` de `VerdictIssued`), y `HeldCall.goal` sale de ahí.

## Otros hallazgos (menores)

| # | Requisito | Dónde | Hallazgo | Corrección |
| --- | --- | --- | --- | --- |
| M-1 | Convenciones / FR-18 | AD-8, `docs/api.md` (Supervisor) | El supervisor devuelve `fits \| does_not_fit` en snake_case; la convención de la arquitectura es camelCase en JSON (`doesNotFit`) | Usar `fits \| doesNotFit` |
| M-2 | FR-18 («una o dos frases») y NFR-5 | AD-8, `/verdicts` | El contrato no limita `explanation` ni fija su idioma; con Ollama puede llegar un párrafo en inglés al panel | AD-8: explicación en español, una o dos frases, truncada a un máximo (por ejemplo 300 caracteres); el modo simulado define sus textos en español |
| M-3 | FR-19 | AD-8 | No dice que una respuesta de Ollama que no se puede interpretar cuenta como fallo | «Respuesta no interpretable = fallo → `Unavailable`» |
| M-4 | NFR-5 | AD-8 | «Sin objetivo declarado» está escrito en el AD; AD-16 pide los textos en JSON de `Domain` | Darle clave en los textos de `Domain` |
| M-5 | FR-16 / FR-12 | `docs/api.md`, `expired` | `{maxWait}` puede leerse de la espera máxima vigente, que AD-5 permite cambiar después de retener | El texto usa el plazo aplicado (`expires_at − held_at`) |
| M-6 | FR-16, FR-17 | AD-2 | Solo se ve a la api publicar `calls:resolved`; no se dice que la gateway lo publique al aplicar `Expired` (también desde el barrido) y `CancelledByAgent` | «Toda transición desde `Pending` publica `calls:resolved`, la haga quien la haga» |
| M-7 | FR-16 (sin corte por tiempo) | AD-5 | El progreso se describe solo «durante la espera». El supervisor puede tardar 30 s antes de retener y el reenvío tras aprobar tampoco está cubierto | El progreso empieza al recibir la llamada y dura hasta la respuesta, retenida o no |
| M-8 | FR-21 | AD-11 | No se dice si la comparación de nombres sensibles distingue mayúsculas ni si alcanza a objetos anidados | Comparación sin distinguir mayúsculas y recursiva en objetos y listas |
| M-9 | FR-22 | `modelo-datos.md`, Cálculos | El porcentaje de aprobación humana divide entre cero en una sesión sin llamadas | `null` si `count(tool_calls) = 0`; el panel muestra «—» |
| M-10 | FR-12 / FR-5 | `docs/api.md`, errores al agente | No hay texto para una llamada a una herramienta retirada o desconocida (agente con la lista antigua) ni para `declare_goal` con objetivo vacío | Añadir `unknown_tool` e `invalid_goal` a los textos de `Domain` |
| M-11 | FR-9 («el objetivo es el primer evento») | AD-13 / `modelo-datos.md` | Si el agente llama antes de declarar el objetivo, el primer evento es `CallReceived`. El comportamiento (retener) está claro, pero no se reconoce esa desviación | Una frase: el objetivo es el primer evento cuando el agente sigue la descripción de `declare_goal`; si no, las llamadas previas quedan retenidas por FR-11 |
| M-12 | Principio 7 / PRD §7.1 | Repositorio, `deploy/claude-code/` | Solo un comentario. Faltan las claves (`managedMcpServers`, `allowedMcpServers` con `allowManagedMcpServersOnly`), la prohibición de `managed-mcp.json`, las rutas por sistema (`C:\Program Files\ClaudeCode\`, `/etc/claude-code/`) y cómo lleva cada agente su `Bearer` | Una fila en Structural Seed o una nota en AD-14 |
| M-13 | Anexo del PRD, usuarios de prueba | AD-14 | No fija los cuatro usuarios (uno por rol y uno con los tres) | Añadirlo a AD-14 |
| M-14 | FR-3 | `docs/api.md`, Internas | `POST /internal/servers` no recoge `409 server_name_taken`, que sí devuelve la api pública; quien escribe `servers` es la gateway | Añadir el `409` al contrato interno |
| M-15 | FR-10 | AD-6 | `sessions.mcp_session_id` es único, pero no se dice qué pasa si otro agente presenta un `Mcp-Session-Id` ajeno | `SessionResolver` rechaza el par si el agente no coincide |
| M-16 | SM-4 / NFR-3 | Structural Seed, Despliegue | `docker compose up` desde `deploy/` necesita el `.env`; no se dice si hay que copiar `.env.example` ni qué datos de prueba trae el servidor de ejemplo (tareas duplicadas para UJ-2) | Indicar el paso (`cp .env.example .env` o valores por defecto en el compose) y la semilla de `sample-server` |

## Observación de proporción (no es un fallo frente al PRD)

Redis, el backplane de SignalR y las claves de Data Protection compartidas existen para poder tener varias réplicas, que el propio documento deja en Deferred. Con una réplica, `LISTEN/NOTIFY` de PostgreSQL haría de timbre sin un servicio más. No contradice ningún requisito, pero choca con el «ligero» de la visión y con la regla 3 de `CLAUDE.md` («mejor corto y coherente que completo»). Decisión de Francisco; no se propone cambio.

## Trazabilidad comprobada

| Entrada | Estado |
| --- | --- |
| FR-1, FR-2 | Cubiertos (AD-14, `docs/api.md` con roles por operación) |
| FR-3 | Cubierto (AD-10); ver M-14 |
| FR-4 | **Hueco H-1** |
| FR-5 | Cubierto (`tools.is_active`); ver H-4 y M-10 |
| FR-6, FR-7, FR-8 | Cubiertos (AD-7: lectura sin caché, propuesta calculada, manual respetada) |
| FR-9 | Cubierto (`declare_goal`, `GoalDeclared` con `previousGoal`); ver M-11 |
| FR-10 | Cubierto (AD-6, AD-14); ver M-15 |
| FR-11 | Cubierto (AD-7); ver H-6 |
| FR-12 | Cubierto (`docs/api.md`, errores con `isError`); ver M-5 y M-10 |
| FR-13 | Cubierto (AD-2, `callHeld`, menos de 2 s); ver H-6 |
| FR-14 | Cubierto (AD-4, `409 already_resolved`, motivo genérico); ver H-2 |
| FR-15 | Cubierto (`session_grants` en la misma transacción); ver H-6 |
| FR-16 | Cubierto (AD-5, 5 min por defecto, de 1 a 30); ver M-5 y M-7 |
| FR-17 | **Hueco H-2** |
| FR-18, FR-19, FR-20 | Cubiertos (AD-8, 30 s, `Simulated` por defecto); ver M-1 a M-3 |
| FR-21 | Cubierto (AD-11, AD-13, `isError` normalizado); ver M-8 |
| FR-22, FR-23 | Cubiertos (`docs/api.md`, Sesiones; orden por `occurred_at` e `id`); ver M-9 |
| NFR-1 | Cubierto (AD-15, red `servers`) |
| NFR-2 | Cubierto (AD-10, cifrado); ver H-3 |
| NFR-3 | Cubierto (compose, perfil `ollama`); ver M-16 |
| NFR-4 | Cubierto (compose en Linux y Docker Desktop) |
| NFR-5 | Cubierto (AD-16); ver M-2 y M-4 |
| SM-1, SM-3, SM-C1 | **Hueco H-5** |
| SM-2, SM-4, SM-5 | Cubiertos (E2E, compose, porcentaje en `GET /api/sessions`) |
| Pregunta abierta 1 (camino de espera) | Resuelta: A (AD-5) |
| Pregunta abierta 2 (modelo de Ollama) | En Deferred, correcto |
| Pregunta abierta 3 (casos del supervisor) | Solo la carpeta; ver H-5 |
| Pregunta abierta 4 (límite de la sesión) | Resuelta (AD-6) |
| Anexo del PRD: progreso cada 10 s con `message` | Cubierto (AD-5) |
| Anexo del PRD: paso a segundo plano a los 120 s | **Falta**; ver H-2 |
| Anexo del PRD: comprobar `destructiveHint` en la especificación | **Falta**; ver H-1 |
| Anexo del PRD: usuarios de prueba (cuatro) | Parcial; ver M-13 |
| Anexo del PRD: integración continua | Cubierto (comentario en `.github/workflows/`) |
| Anexo del brief: `HttpClient` sin límite | Cubierto (AD-5) |
| Anexo del brief: `isError` nulo | Cubierto (AD-13) |
| Anexo del brief: cancelación propagada al servidor | **Falta**; ver H-2 |
| Anexo del brief: Tasks de MCP (camino B) | En Deferred, correcto |
| Principios 1 a 6 y 8 | Cubiertos; ver H-3 para el 1 |
| Principio 7 (configuración gestionada) | Parcial; ver M-12 |
