---
name: 'Holdpoint'
type: architecture-spine
purpose: build-substrate
altitude: initiative
paradigm: 'Servicios distribuidos con base de datos compartida y un único escritor por tabla; gateway en puertos y adaptadores (hexagonal)'
scope: 'MVP de Holdpoint: gateway MCP, bff del panel, supervisor, panel y servidor de ejemplo (FR-1 a FR-23, NFR-1 a NFR-5)'
status: final
created: '2026-11-28'
updated: '2026-12-01'
binds: [FR-1, FR-2, FR-3, FR-4, FR-5, FR-6, FR-7, FR-8, FR-9, FR-10, FR-11, FR-12, FR-13, FR-14, FR-15, FR-16, FR-17, FR-18, FR-19, FR-20, FR-21, FR-22, FR-23, NFR-1, NFR-2, NFR-3, NFR-4, NFR-5]
sources:
  - ../../prds/prd-holdpoint-2026-11-26/prd.md
  - ../../prds/prd-holdpoint-2026-11-26/addendum.md
  - ../../briefs/brief-holdpoint-2026-11-26/addendum.md
  - ../../ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md
  - ../../ux-designs/ux-holdpoint-2026-11-27/DESIGN.md
  - ../../../../docs/vision/vision-producto.md
companions:
  - ../../../../docs/modelo-datos.md
  - ../../../../docs/api.md
---

# Architecture Spine — Holdpoint

Contrato de consistencia para construir el MVP. Fija solo lo que dos piezas construidas por separado podrían decidir de forma incompatible. El modelo de datos con sus campos está en [docs/modelo-datos.md](../../../../docs/modelo-datos.md), y el contrato de la API, en [docs/api.md](../../../../docs/api.md). Los términos son los del [glosario del PRD](../../prds/prd-holdpoint-2026-11-26/prd.md#3-glosario); su nombre en el código está en [Glossary → Code](#glossary--code).

## Design Paradigm

**Servicios distribuidos sobre una base de datos compartida, con un único escritor por tabla.** Cada servicio tiene una responsabilidad y se despliega por separado. PostgreSQL es la única fuente de verdad, también del tiempo, y Redis solo avisa. El MVP despliega una réplica de cada servicio, pero ninguna regla impide tener varias.

- **gateway**: puertos y adaptadores. `Core/` contiene el motor de decisión (FR-11), puro y sin E/S. `Adapters/` contiene MCP hacia el agente, MCP hacia los servidores, PostgreSQL, Redis y el cliente del supervisor.
- **bff**: el *backend for frontend* del panel, en capas: controllers, presentación, transformers, servicios y datos (AD-21).
- **supervisor**: capa fina (endpoint → servicio) sobre `Holdpoint.Domain`.
- **Holdpoint.Domain**: biblioteca compartida con los enumerados de todo el sistema y las reglas que gateway y bff aplican igual (AD-9).

```mermaid
flowchart LR
  panel["panel (React, nginx)"] -->|"/api, /hubs"| bff
  bff -->|"HTTP interno :8090"| gateway
  gateway -->|"HTTP interno"| supervisor
  supervisor -.->|"opcional"| ollama
  gateway -->|"MCP HTTP"| servers["servidores MCP"]
  gateway --> pg[(PostgreSQL)]
  bff --> pg
  gateway <-->|"pub/sub"| redis[(Redis)]
  bff <-->|"pub/sub + backplane"| redis
  migrations --> pg
  gateway -. "referencia" .-> domain[[Holdpoint.Domain]]
  bff -. "referencia" .-> domain
  supervisor -. "referencia" .-> domain
  panel -. "enums.ts generado" .-> domain
```

Solo se permiten las dependencias de las flechas del diagrama:
- El panel no llega a la gateway, al supervisor ni a la base de datos.
- El bff no llega a los servidores MCP ni al supervisor.
- `Holdpoint.Domain` no depende de nada de infraestructura.
- En la gateway, `Core/` no depende de `Adapters/`.

## Invariants & Rules

### AD-1 — Servicios separados, sin estado de negocio en memoria

- **Binds:** all
- **Prevents:** que una réplica sea imprescindible, o que dos réplicas tengan visiones distintas del estado.
- **Rule:**
  - **Servicios.** `gateway`, `bff`, `supervisor`, `panel`, `migrations` y `sample-server`, más `postgres`, `redis` y `ollama`.
  - **Estado de negocio.** Las sesiones, el objetivo, las políticas, las llamadas y los permisos de sesión viven solo en PostgreSQL.
  - **Memoria.** Solo puede guardar lo ligado a una petición abierta: la espera de una llamada retenida y su reenvío (AD-5, AD-17).

### AD-2 — PostgreSQL manda; Redis solo avisa

- **Binds:** FR-13, FR-14, FR-16, FR-17
- **Prevents:** perder una decisión si se pierde un mensaje, actuar con un estado sin confirmar o que nadie avise de un cambio.
- **Rule:**
  - **Forma del mensaje.** Lleva solo el `id` afectado.
  - **Quién publica.** Quien hace el `COMMIT` del cambio, y después del `COMMIT`.
  - **Quién recibe.** Vuelve a leer la fila en PostgreSQL antes de actuar. Una réplica de la gateway ignora los `id` que no está esperando.
  - **Ningún flujo depende de que llegue un mensaje.** La gateway vuelve a leer sus llamadas abiertas en cada tick (AD-5), y el panel recarga sus datos al reconectar SignalR. Además, mientras la Bandeja está abierta, el panel vuelve a pedir `GET /api/calls?status=1` (`Pending`) cada 15 s: si se pierde un aviso con la conexión activa, la llamada aparece como mucho 15 s tarde. El aviso sigue siendo el camino normal y el que cumple FR-13.

| Canal | Publica | Cuándo | Escucha |
| --- | --- | --- | --- |
| `holdpoint:calls:held` | gateway | Llamada retenida | bff → `callHeld` |
| `holdpoint:calls:resolved` | bff | `Approved` o `Rejected` | gateway (despierta al esperador) y bff → `callResolved` |
| `holdpoint:calls:resolved` | gateway | `Expired` o `CancelledByAgent`, incluido el barrido | bff → `callResolved` |
| `holdpoint:sessions:event` | quien inserta el evento | Cada evento de sesión | bff → `sessionEvent` |

### AD-3 — Un único servicio escribe en cada tabla

- **Binds:** all
- **Prevents:** dos dueños de una entidad, o dos implementaciones del mismo cambio.
- **Rule:**
  - **Escritor único.** Cada tabla tiene un servicio escritor ([docs/modelo-datos.md](../../../../docs/modelo-datos.md#propiedad)); el resto solo la leen.
  - **Permisos de PostgreSQL.** Cada servicio se conecta con su propio rol (`hp_gateway`, `hp_bff`). La migración concede `INSERT`/`UPDATE` solo al escritor de cada tabla y `SELECT` a los lectores.
  - **Excepciones.** Hay dos, y son las únicas:
    1. En `held_calls`, los dos servicios cambian el estado, y solo con las transiciones de AD-4.
    2. En `session_events`, solo se inserta, y cada servicio inserta los eventos de los hechos que él decide: el bff, `CallApproved` y `CallRejected`; la gateway, todos los demás.
  - **Permiso de sesión.** `session_grants` tiene un único escritor, el bff, que la escribe en la misma transacción que `Approved` (AD-4).
  - **Herramientas.** Los ajustes del administrador van en `tool_settings` (bff), separados de lo que declara el servidor (`tools`, gateway).

### AD-4 — Máquina de estados de la llamada retenida

- **Binds:** FR-14, FR-15, FR-16, FR-17
- **Prevents:** decisiones contradictorias entre responsables o réplicas, aprobar fuera de plazo, aprobar una llamada que ya nadie espera o resucitar una ya resuelta.
- **Rule:**
  - **Estados.** `Pending → Approved | Rejected | Expired | CancelledByAgent`. Todos los finales son definitivos.
  - **Una transición = un `UPDATE` condicionado**, en la misma transacción que su evento (AD-13). Una fila afectada significa que gana; ninguna, que no aplica, y quien la intentó vuelve a leer y responde con el estado real.
    - `Approved` y `Rejected` (bff): `WHERE status = 1 /* Pending */ AND expires_at > clock_timestamp() AND lease_until > clock_timestamp()`.
    - `Expired` (gateway): `WHERE status = 1 /* Pending */ AND expires_at <= clock_timestamp()`.
    - `CancelledByAgent` (gateway): `WHERE status = 1 /* Pending */`, cuando el agente abandona la espera o cuando vence `lease_until` (AD-18).
  - **Permiso de sesión.** Se inserta con `ON CONFLICT (sessions_id, tools_id) DO NOTHING` en la transacción de `Approved`. Solo afecta a las llamadas que se deciden después de su `COMMIT`; una llamada retenida nunca se vuelve a evaluar.
  - **Dónde se definen.** Las transiciones válidas se definen en `Holdpoint.Domain`.

### AD-5 — Espera con la llamada abierta y progreso (camino A)

- **Binds:** FR-12, FR-13, FR-16, FR-17
- **Prevents:** que el agente corte por su propio límite de tiempo, que haya un segundo mecanismo de espera, o que una llamada se quede pendiente para siempre.
- **Rule:**
  - **Cómo espera.** La gateway mantiene abierta la respuesta de `tools/call` y envía `notifications/progress` cada 10 s, con un `message` en español que dice cuánto queda. El progreso empieza al recibir la llamada, no al retenerla: también cubre a las que no se retienen mientras esperan al supervisor o al servidor.
  - **En cada tick** vuelve a leer `held_calls` y renueva `lease_until` (AD-18).
  - **Plazo.** `expires_at` se fija al retener la llamada, con la espera máxima vigente en ese momento y el reloj de PostgreSQL. Los cambios posteriores de la espera máxima no afectan a las pendientes.
  - **Caducidad.** Al vencer el plazo, la gateway aplica `Expired`.
  - **Cancelación.** Si el agente abandona (la petición se aborta o llega `notifications/cancelled`), aplica `CancelledByAgent`.
  - **Barrido.** Uno periódico, y otro al arrancar, en cualquier réplica: aplica `Expired` a las `Pending` con el plazo vencido y `CancelledByAgent` a las que tienen el arrendamiento vencido. Si han vencido los dos, gana `CancelledByAgent` (`LeaseExpired`): nadie esperaba ya, así que no se registra un error que el agente no recibió.
  - **Único camino** de espera del MVP.

### AD-6 — Sesión con identificador emitido por la gateway, transporte sin estado

- **Binds:** FR-9, FR-10, FR-11, FR-15, FR-22
- **Prevents:** que cada pieza deduzca la sesión a su manera, atar un agente a una réplica, o rehacer el sistema al cambiar la forma de identificar la sesión.
- **Rule:**
  - **Transporte.** La gateway sirve MCP en `HttpServerSessionMode.Stateless`, con la revisión 2026-07-28 del protocolo, que ya no tiene `Mcp-Session-Id`.
  - **Abrir una sesión.** `declare_goal` sin identificador crea una sesión y devuelve su identificador. Con un identificador válido, cambia el objetivo de esa sesión (FR-9).
  - **Argumento `holdpoint_session`.** La gateway añade este argumento al esquema de cada herramienta que ofrece. Lo retira antes de reenviar la llamada al servidor y no lo guarda entre los argumentos.
  - **Resolución.** Un único componente (`SessionResolver`, en `Adapters/`) traduce agente autenticado + `holdpoint_session` → `sessions.id`. Un identificador ausente, desconocido o de otro agente lleva a la **sesión implícita** del agente: una por agente, sin objetivo. Así, todo lo que no sea de solo lectura se retiene (FR-11).
  - **Fuera del resolvedor**, todo usa solo `sessions.id`.

### AD-7 — Motor de decisión en el núcleo de la gateway

- **Binds:** FR-6, FR-7, FR-8, FR-11, FR-15
- **Prevents:** aplicar las reglas en otro orden, con datos desfasados o con una combinación de datos que nunca existió, o mostrar al responsable algo distinto de lo que se evaluó.
- **Rule:**
  - **Orden.** `Gateway.Core` aplica el de FR-11 tal cual:
    1. **Bloquear.**
    2. **Solo lectura con permitir:** sin supervisor. Aquí solo cuenta la política efectiva, no el permiso de sesión.
    3. **Supervisor.**
    4. **Permitir:** por política efectiva o permiso de sesión, con `Fits`.
    5. **Retener.**
  - **Lectura de datos.** Herramienta, ajustes, permiso de sesión, objetivo y espera máxima se leen **en una sola sentencia** en cada llamada, sin caché.
  - **Valores aplicados.** Se guardan en `tool_calls` (clasificación, política, origen, permiso, `goal_applied`, veredicto). El supervisor recibe `goal_applied`, y el bff y el panel solo muestran esos valores.
  - **Clasificación efectiva** = la corrección del administrador, si existe; si no, la derivada (AD-9).
  - **Política efectiva** = la manual, si existe; si no, `Domain.ProposedPolicy(clasificación efectiva)`. La política propuesta no se guarda.
  - **`declare_goal`** no pasa por el motor ni se reenvía.
  - **Alcance del motor.** Solo se aplica a `tools/call` de herramientas de servidores. Los demás métodos MCP los responde la gateway sin reenviarlos, y hacia los servidores no declara capacidades de cliente (`sampling`, `elicitation`, `roots`). El detalle está en [docs/api.md](../../../../docs/api.md#métodos-mcp).

### AD-8 — Supervisor como servicio sin estado

- **Binds:** FR-18, FR-19, FR-20
- **Prevents:** veredictos con formas distintas, o que un fallo del supervisor deje pasar una llamada.
- **Rule:**
  - **Quién lo llama.** Solo la gateway, con `POST /verdicts` ([docs/api.md](../../../../docs/api.md#supervisor)), y solo en el paso 3 de AD-7.
  - **Qué recibe.** `goal_applied`, la herramienta (nombre y descripción) y los argumentos ya ocultos.
  - **Qué devuelve.** `verdict` 1 (`Fits`) o 2 (`DoesNotFit`), con `explanation`: en español, de una o dos frases y 300 caracteres como máximo.
  - **Fallo.** La gateway pone `Unavailable` si el supervisor falla o no responde en su tiempo máximo (30 s por defecto, `HP_SUPERVISOR_TIMEOUT_SECONDS`), con la explicación «El supervisor falló al evaluar la llamada.» o «El supervisor no respondió a tiempo.», textos de `Domain`. Todo veredicto lleva explicación.
  - **Sesión sin objetivo.** No se llama al supervisor: el veredicto es `Unavailable` con la explicación «Sin objetivo declarado».
  - **Modos.** `Simulated` (reglas deterministas en configuración; el modo por defecto) y `Ollama`.

### AD-9 — Biblioteca compartida `Holdpoint.Domain`

- **Binds:** FR-4, FR-7, FR-8, FR-12, FR-14, FR-21
- **Prevents:** reglas duplicadas que divergen entre la gateway y el bff.
- **Rule:** contiene los enumerados de todo el sistema y exactamente las reglas que gateway y bff aplican igual:
  - **Enumerados.** Todos los de [docs/modelo-datos.md](../../../../docs/modelo-datos.md#enumerados), como enumerados de C# con el valor explícito de cada número. Es la única definición: la base de datos y la API guardan y envían el número, y gateway, bff y supervisor usan estos tipos.
  - **Panel.** Usa `src/panel/src/domain/enums.ts`, generado desde estos enumerados por reflexión. Una prueba de `Holdpoint.Domain.Tests` falla si el fichero no coincide, y con `HP_UPDATE_ENUMS=1` lo reescribe. El fichero no se edita a mano.
  - **Clasificación** a partir de las anotaciones, evaluada en este orden (comprobado en la especificación de MCP 2026-07-28: `readOnlyHint` vale `false` por defecto y `destructiveHint` vale `true`, solo con `readOnlyHint == false`):
    1. sin `readOnlyHint` ni `destructiveHint` → `Unannotated`;
    2. `readOnlyHint: true` → `ReadOnly`;
    3. `destructiveHint: false` explícito → `Normal`;
    4. el resto → `Destructive`.
  - **Política propuesta.**
  - **Estados y transiciones** de AD-4.
  - **Ocultación** de argumentos sensibles.
  - **Errores al agente:** sus claves y textos.

  No tiene dependencias de infraestructura. Contiene las reglas compartidas y las que fijan el contrato con el agente o con el panel (textos de error, clasificación, ocultación), aunque hoy las aplique un solo servicio; el resto de reglas viven en su servicio. Gateway, bff y supervisor se despliegan con la misma versión de la biblioteca.

### AD-10 — Solo la gateway tiene las credenciales de los servidores

- **Binds:** FR-3, FR-5, NFR-2
- **Prevents:** que una credencial quede expuesta en el bff, el panel, los logs, los eventos o las copias de seguridad.
- **Rule:**
  - **Alta y relectura.** Las hace la gateway: el bff reenvía la petición por HTTP interno (AD-15), a `HP_GATEWAY_INTERNAL_URL`, y nunca guarda la credencial. Plazo de la gateway hacia el servidor: 10 s (`HP_GATEWAY_CONNECT_TIMEOUT_SECONDS`), que incluyen la conexión, `initialize` y `tools/list`. El bff espera a la gateway 30 s (`HP_BFF_GATEWAY_TIMEOUT_SECONDS`), más que ella, para no dar por fallida un alta que la gateway sí guarda; solo responde `503 gateway_unavailable` si no llega a la gateway o esta no responde en ese plazo.
  - **Cómo se presenta.** La gateway envía la credencial al servidor MCP como `Authorization: Bearer <credencial>`. Es opcional (FR-3): sin ella, no envía esa cabecera y `credential_encrypted` queda a `NULL`. `sample-server` la compara con `HP_SAMPLE_SERVER_TOKEN`.
  - **Cifrado.** Se guarda en `servers.credential_encrypted` con AES-GCM (nonce aleatorio de 12 bytes, guardado delante del texto cifrado y su etiqueta) y una clave de 32 bytes que la gateway deriva con SHA-256 del texto de `HP_GATEWAY_CREDENTIAL_KEY`, que solo tiene ella. Así el valor de prueba sigue la regla `prueba-` de AD-24. Si se pierde la clave, hay que volver a registrar los servidores.
  - **Dónde no aparece.** Nunca va en una respuesta del bff, en un log ni en un evento.
  - **Alta atómica.** Si la conexión o la lectura de herramientas falla, el alta no guarda nada.
  - **Datos de prueba.** El servidor de ejemplo no se precarga: se registra en la demo (UJ-1) con la URL `http://sample-server:8080/mcp` y el token de `HP_SAMPLE_SERVER_TOKEN`, los dos en `.env.example`.

### AD-11 — Se oculta una vez, a la entrada

- **Binds:** FR-13, FR-21, FR-23
- **Prevents:** que un argumento sensible quede oculto en un sitio y visible en otro.
- **Rule:**
  - **Cuándo.** La gateway oculta los argumentos sensibles con `Domain` en cuanto recibe la llamada, antes de guardarla, escribirla en un log, enviarla al supervisor o avisar al bff.
  - **Cómo.** Se oculta la clave en cualquier nivel del JSON, sin distinguir mayúsculas, y el valor se sustituye por `"••••••"`.
  - **Lista.** Se configura en la gateway; por defecto, `password`, `token`, `secret` y `api_key`.
  - **Servidor MCP.** Solo él recibe los argumentos originales.
  - **Logs del SDK y de HTTP.** No registran cuerpos de petición.

### AD-12 — Un único dueño del esquema

- **Binds:** all
- **Prevents:** migraciones en carrera y esquemas divergentes entre servicios.
- **Rule:**
  - **Dueño.** Las migraciones SQL de `db/migrations/` (AD-22) definen todo el esquema, y también los roles y los `GRANT` de AD-3. Las aplica `Holdpoint.Data.Migrations`, un ejecutable con DbUp.
  - **Cuándo se aplica.** Lo ejecuta el servicio `migrations`, que termina antes de que arranquen `gateway` y `bff`.
  - **Servicios.** Cada uno accede solo a sus tablas, con su rol y con las consultas de su carpeta de `db/queries/` (AD-22), y nunca migra.

### AD-13 — Tablas de estado y registro de eventos de solo inserción

- **Binds:** FR-9, FR-21, FR-22, FR-23
- **Prevents:** que el estado y el historial se contradigan, un historial que se pueda modificar, o un orden distinto según quién lea.
- **Rule:**
  - **Estado e historial.** El estado actual vive en sus tablas (`sessions`, `tool_calls`, `held_calls`). Cada hecho se inserta en `session_events`, que nunca se modifica ni se borra.
  - **Misma transacción.** Un cambio de estado y su evento se guardan juntos.
  - **Orden.** El de `session_events.seq` (identidad de PostgreSQL).
  - **Veredicto.** Toda llamada inserta `VerdictIssued`; si no pasó por el supervisor, con `skipReason` (`VerdictSkipReason`: 1 `ReadOnly`, 2 `Blocked`).
  - **Respuesta de la herramienta.** Se guarda en `ToolResponded`, con `isError` normalizado: `null` → `false`.
  - **Llamadas directas.** Las que pasan sin retener también generan sus eventos.

### AD-14 — Tres canales de autenticación

- **Binds:** FR-1, FR-2, FR-10
- **Prevents:** que cada servicio autentique a su manera, o que una operación quede sin control de rol.
- **Rule:**
  - **Navegador → bff.** Cookie de ASP.NET Core (`HttpOnly`, `Secure` fuera de desarrollo, `SameSite=Strict`), con los roles como claims. Cada endpoint y el hub declaran el rol que exigen. Las claves de Data Protection se guardan en PostgreSQL (tabla del bff, con un `IXmlRepository` propio, AD-22), para que sobrevivan a reinicios y las compartan las réplicas.
  - **Agente → gateway.** `Authorization: Bearer <token>`. Sin token válido, `401` y no ve herramientas.
  - **Servicio → servicio** (bff → gateway, gateway → supervisor). Cabecera `X-Holdpoint-Service-Key`, y solo en puertos de la red interna (AD-15).
  - **Usuarios y agentes de prueba.** Vienen de `.env.example`, en claro, porque son de prueba y quien evalúa los necesita (SM-4): cuatro usuarios (uno por rol y uno con los tres) como `HP_USERS__n__NAME`, `__DISPLAY_NAME`, `__PASSWORD` y `__ROLES` (nombres de `Role` separados por comas, por ejemplo `Admin,Approver`), que lee el bff, y los agentes como `HP_AGENTS__n__NAME` y `__TOKEN`, que lee la gateway. Los `NAME` de los agentes son únicos en la configuración. Al arrancar, el bff calcula el hash de las contraseñas con el `PasswordHasher` de ASP.NET Core y la gateway, el SHA-256 de los tokens; en memoria solo quedan los hashes. No hay tablas de usuarios ni de agentes.
  - **Nombre visible.** El panel muestra el `displayName` (único en la configuración). Las columnas `*_by` y `session_events.actor` guardan el `displayName` del momento del hecho, como instantánea; el `username` solo sirve para entrar.

### AD-15 — El aislamiento lo garantiza la red

- **Binds:** NFR-1, NFR-2, NFR-3, NFR-4
- **Prevents:** que el agente se salte la gateway, que llegue a sus operaciones internas o que se publique un puerto interno.
- **Rule:**
  - **Puertos publicados.** Solo dos: `gateway:8080` (únicamente `/mcp`) y `panel:8081`.
  - **Rutas internas de la gateway.** `/internal/*` solo responde en `:8090`, un endpoint propio de Kestrel en la red `internal`, sin publicar.
  - **Red `servers`.** La comparten únicamente `gateway` y `sample-server`.
  - **Panel.** Su nginx sirve los estáticos, con *fallback* a `index.html`, y hace de proxy de `/api` y `/hubs` hacia el bff: mismo origen y sin CORS.
  - **Pruebas.** La prueba de SM-2 comprueba también que `/internal` no responde desde fuera.

### AD-16 — Idioma

- **Binds:** all, NFR-5
- **Prevents:** mezclar idiomas en los identificadores, o meter textos de la interfaz en el código.
- **Rule:**
  - **En inglés:** identificadores, clases, tablas, columnas, rutas, eventos, canales, nombres de herramientas MCP (`declare_goal`, `list_tasks`, `delete_task`, `edit_task`) y el argumento `holdpoint_session`.
  - **En español:** los comentarios, la microcopia del panel, las descripciones de las herramientas, las explicaciones del supervisor y los mensajes al agente.
  - **Textos.** Viven en ficheros JSON con una clave por texto: en el panel, para la interfaz; en `Holdpoint.Domain`, para los errores al agente.

### AD-17 — Un único esperador por llamada, y reenvío tras aprobar

- **Binds:** FR-12, FR-14, FR-15, FR-16, FR-21
- **Prevents:** reenviar dos veces una llamada destructiva, perder el resultado o reenviar algo que ya está bloqueado.
- **Rule:**
  - **Esperador.** Cada llamada retenida tiene un único esperador: la petición abierta del agente en la réplica que la recibió. El aviso de Redis y el tick solo lo despiertan.
  - **Reclamar antes de reenviar.** `UPDATE tool_calls SET forwarded_at = clock_timestamp() WHERE id = @id AND forwarded_at IS NULL`. Solo reenvía si afecta a una fila.
  - **Antes de reenviar una aprobada** vuelve a comprobar `Block`. Si ahora está bloqueada, devuelve `blocked_by_policy`.
  - **Mientras el servidor ejecuta,** el progreso continúa.
  - **Plazo hacia el servidor.** El reenvío usa su propio token de cancelación, con `HP_GATEWAY_SERVER_TIMEOUT_SECONDS` (120 s por defecto), y termina aunque el agente corte. El resultado se guarda en `ToolResponded`, se pueda entregar o no.
  - **Si el servidor no da un resultado.** Una respuesta HTTP que no es 2xx da `server_http_error`, con el código HTTP en el texto al agente. Cualquier otra respuesta que no sea un `CallToolResult` válido (error JSON-RPC, cuerpo inválido), un fallo de conexión o el plazo agotado dan `server_unavailable`. En los dos casos, `outcome = ServerUnavailable` y `ErrorReturned` ([docs/modelo-datos.md](../../../../docs/modelo-datos.md#tool_calls)).
  - **Si el agente ya no está** cuando la llamada pasa a `Approved`, no se reenvía: `outcome = NotDelivered` y evento `CallAbandoned`.

### AD-18 — Un solo reloj y un arrendamiento por petición abierta

- **Binds:** FR-14, FR-16, FR-17
- **Prevents:** decisiones distintas según el reloj de cada contenedor, o llamadas abiertas para siempre si muere una réplica.
- **Rule:**
  - **Reloj.** Toda marca de tiempo de negocio la pone PostgreSQL (`clock_timestamp()`), nunca el reloj de un servicio.
  - **Arrendamiento.** `tool_calls.lease_until` se fija al recibir la llamada (ahora + 30 s) y `held_calls.lease_until` al retenerla. La gateway renueva los dos en cada tick mientras la llamada está en curso, también mientras está retenida.
  - **Barrido.** Con el arrendamiento vencido, una `held_calls` en `Pending` pasa a `CancelledByAgent`, y su `tool_calls` se cierra en la misma transacción con `outcome` `CancelledByAgent`. El barrido de `tool_calls` solo toca las que siguen `InProgress` con el arrendamiento vencido y sin `held_calls` en `Pending`: pasan a `NotDelivered` con `CallAbandoned`.
  - **Ciclo de vida de `outcome`.** Lo escribe siempre la gateway, con la tabla de transiciones de [docs/modelo-datos.md](../../../../docs/modelo-datos.md#tool_calls): cada llamada termina en un único `outcome` y sus eventos se insertan en la misma transacción.
  - **Hora del servidor.** El bff devuelve `serverTime` junto a cada `HeldCall`, para que el panel calcule la cuenta atrás sin depender del reloj del navegador.

### AD-19 — Espacio de nombres de las herramientas

- **Binds:** FR-3, FR-5, FR-9
- **Prevents:** reenvíos ambiguos cuando dos servidores declaran la misma herramienta, o choques con lo propio de Holdpoint.
- **Rule:**
  - **Nombres únicos.** Las herramientas se exponen con su nombre tal cual, y ese nombre es único entre todos los servidores activos.
  - **Nombres reservados.** `declare_goal`, como herramienta, y `holdpoint_session`, como argumento.
  - **Conflictos.** Si el alta o la relectura de un servidor traen un nombre ya ofrecido o un nombre reservado, fallan con `409 tool_conflict` y no guardan nada.

### AD-20 — El código genera el contrato OpenAPI

- **Binds:** FR-1 a FR-8, FR-13 a FR-16, FR-22, FR-23
- **Prevents:** que el contrato publicado y el bff digan cosas distintas, o que el contrato cambie sin que nadie lo revise.
- **Rule:**
  - **Fuente de verdad.** El código del bff. `Microsoft.AspNetCore.OpenApi` genera el documento OpenAPI 3.1 desde los endpoints, con dos transformadores: los enumerados como enteros con `x-enum-varnames` leídos de `Holdpoint.Domain` (AD-9), y los errores como `ProblemDetails` con `code`/`codeDesc` y `reason`/`reasonDesc`.
  - **Contrato publicado.** `docs/openapi.yaml`, en el repositorio. No se edita a mano.
  - **Tres capas:**
    1. **Al compilar.** El bff escribe el documento en cada `dotnet build` (`Microsoft.Extensions.ApiDescription.Server`), así que `git status` muestra el cambio en cuanto se produce, venga del bff o de `Domain`.
    2. **Hook `pre-commit` de git** (`.githooks/`). Si el commit incluye cambios en `src/Holdpoint.Bff/` o `src/Holdpoint.Domain/` y `docs/openapi.yaml` tiene cambios sin añadir, rechaza el commit con «El contrato OpenAPI ha cambiado: revísalo y añádelo». Nunca añade el fichero por su cuenta.
    3. **Prueba de contrato** en `Holdpoint.Bff.Tests`, también en CI. Levanta el bff en memoria, pide el documento y lo compara con `docs/openapi.yaml`; si difieren, falla. Con `HP_UPDATE_OPENAPI=1` lo reescribe. Es la garantía: cubre los clones sin hooks y los commits con `--no-verify`.
  - **Transición.** El objetivo de los tres endpoints principales está escrito a mano en `docs/openapi-objetivo.yaml`, que no se genera ni lo compara la prueba de contrato. Desde la historia 0.5, `docs/openapi.yaml` lo genera el bff. Cada historia que implementa uno de esos endpoints acepta el documento generado solo si coincide con el objetivo en su endpoint; cada diferencia se resuelve cambiando el código o el contrato a conciencia. El hook y la prueba llegan con el primer endpoint.
  - **[docs/api.md](../../../../docs/api.md).** Cuando exista el documento generado, su parte REST se queda en la lista de rutas y roles y remite a `docs/openapi.yaml` para cuerpos y respuestas. MCP, tiempo real e internas siguen allí, porque no son REST.

### AD-21 — El bff, backend exclusivo del panel, en capas

- **Binds:** FR-1 a FR-8, FR-13 a FR-17, FR-22, FR-23
- **Prevents:** lógica de negocio en los endpoints, entidades de la base de datos expuestas al panel, o contratos que cambian al cambiar una tabla.
- **Rule:**
  - **BFF.** El bff es el *backend for frontend* del panel: su único cliente. Sus contratos se hacen a la medida de las pantallas de EXPERIENCE.md, no como una API genérica. Los agentes nunca lo usan: hablan con la gateway por MCP.
  - **Capas** de `Holdpoint.Bff`, cada una en su carpeta:

    | Capa | Carpeta | Qué contiene | Qué no hace |
    | --- | --- | --- | --- |
    | Controllers | `Controllers/` | Controladores MVC (`[ApiController]`), uno por recurso (`Auth`, `Servers`, `Tools`, `Settings`, `Calls`, `Sessions`), y el hub `PanelHub`. Rutas, `[Authorize(Roles = …)]`, enlace de modelos, códigos de estado y `ProblemDetails` con una fábrica común | Lógica de negocio, acceso a datos o construir contratos a mano |
    | Presentación | `Presentation/` | Los contratos que ve el panel: `record` de petición y respuesta (`ServerDto`, `HeldCallDto`…), que son los que describe el OpenAPI (AD-20). Usan los enumerados de `Domain` | Lógica: solo tipos |
    | Transformers | `Transformers/` | Escritos a mano, una clase estática por recurso (`ServerTransformer.ToDto(…)`): funciones puras que pasan los modelos de los servicios a contratos y al revés, incluido `serverTime` | Entrada y salida, reglas de negocio o librerías de mapeo |
    | Servicios | `Services/` | La lógica de aplicación: transiciones de AD-4, llamadas a la gateway (AD-10), avisos de Redis (AD-2) | Conocer los contratos de presentación |
    | Datos | `Data/` | Repositorios que ejecutan con Dapper las consultas de `db/queries/bff/` (AD-22) y los modelos de fila que devuelven | Salir de los servicios: las entidades nunca llegan a un controller ni al panel |

  - **Dependencias permitidas.** Controllers → Servicios, Transformers y Presentación. Transformers → Presentación, modelos de los servicios y `Domain`. Servicios → Datos y `Domain`. Presentación → `Domain` (solo los enumerados). Nadie depende de Controllers.
  - **Tiempo real.** `PanelHub` es parte de Controllers: envía contratos de Presentación construidos por los Transformers, los mismos que devuelve la API REST.
  - **Pruebas.** Los Transformers tienen pruebas unitarias sin E/S. Los controllers se prueban con el bff en memoria, junto con la prueba de contrato de AD-20.
  - **Alcance.** Solo el bff. La gateway sigue con puertos y adaptadores (Core y Adapters) y el supervisor, con un solo endpoint, es una capa fina.

### AD-22 — Todo el SQL vive en `db/`, fuera del código

- **Binds:** all
- **Prevents:** consultas escondidas en el código que nadie revisa, SQL generado que no se puede leer, o dos versiones de la misma consulta.
- **Rule:**
  - **Dónde.** Todo el SQL del sistema está en `db/`, en la raíz del repositorio, y en ningún otro sitio:

    ```text
    db/
      migrations/          # esquema, índices, roles y GRANT: V001__initial_schema.sql, V002__…
      queries/
        gateway/           # p. ej. decision_context_read.sql, held_calls_expire.sql, tool_calls_claim_forward.sql
        bff/               # p. ej. held_calls_approve.sql, sessions_list.sql, data_protection_keys_insert.sql
    ```

  - **Una consulta, un fichero.** Nombre en inglés (AD-16) con la forma `<tabla>_<operación>.sql`. Cada fichero empieza con un comentario en español: qué hace, qué AD o FR la gobierna, sus parámetros y lo que devuelve.
  - **Parámetros.** Siempre con nombre (`@id`), nunca concatenando texto.
  - **Ejecución.** Gateway y bff ejecutan las consultas con Dapper sobre Npgsql, cada uno con su rol de PostgreSQL (AD-3). Cada servicio incrusta como recursos solo su carpeta de `db/queries/` y la carga entera al arrancar en un catálogo (`SqlCatalog`): si el código pide un nombre que no existe, el servicio no arranca.
  - **Sin SQL en el código.** Ningún literal de C# contiene SQL. Dos pruebas lo garantizan:
    - en cada servicio, todo fichero de su carpeta lo usa el código, y todo nombre que usa el código existe;
    - en CI, una búsqueda en `src/` de `SELECT `, `INSERT INTO`, `UPDATE ` y `DELETE FROM` dentro de literales falla si encuentra alguno.
  - **Migraciones.** El servicio `migrations` aplica `db/migrations/` con DbUp, en orden y una sola vez, y anota las aplicadas en `schema_versions`, configurada con `JournalToPostgresqlTable("public", "schema_versions")` porque el nombre por defecto de DbUp es otro (AD-12). Una migración aplicada no se modifica: cada cambio es un fichero nuevo. Las contraseñas de los roles llegan como variables de DbUp desde `.env`, nunca escritas en el fichero.
  - **Data Protection.** Las claves de la cookie (AD-14) se guardan con un `IXmlRepository` propio del bff que usa sus consultas de `db/queries/bff/`, sin EF Core.

### AD-23 — Panel por componentes reutilizables

- **Binds:** FR-1 a FR-23 (todas las pantallas del panel), NFR-5
- **Prevents:** la misma pieza repetida con variaciones en cada pantalla, estilos fuera de los tokens de DESIGN.md, o componentes que piden datos por su cuenta y no se pueden probar ni ver aislados.
- **Rule:**
  - **Base.** Componentes propios, sin librería de componentes, con los tokens de DESIGN.md como variables CSS (`tokens.css`) y CSS Modules. Ningún componente usa un color, tamaño o espaciado literal.
  - **`tokens.css`.** Sigue las tres capas de DESIGN.md. La paleta va como variables `--paleta-*` (`--paleta-azul-600`), y es el único sitio con valores. Los colores semánticos van como variables con su nombre sin sufijo (`--acento`): en `:root` apuntan a la paleta con los valores claros, y dentro de `@media (prefers-color-scheme: dark)` se redefinen con los de su pareja `-oscuro`. Los componentes usan solo los semánticos sin sufijo: nunca `--paleta-*` ni un nombre `-oscuro`.
  - **Tres capas** en `src/panel/src/`, que solo importan hacia abajo:

    | Capa | Carpeta | Qué contiene | Qué no hace |
    | --- | --- | --- | --- |
    | Páginas | `pages/` | Una por pantalla de EXPERIENCE.md (`Login`, `Inbox`, `Servers`, `ServerNew`, `Server`, `Sessions`, `Session`, `Settings`), con su ruta y sus hooks de datos: TanStack Query contra el bff y SignalR. Componen componentes | Estilos propios más allá de la disposición |
    | Componentes de dominio | `components/` | Las piezas de Holdpoint: `HeldCallRow` (la petición, con el rechazo y el permiso de sesión en línea), `VerdictBadge`, `HeldCallStatusBadge`, `PolicySelect`, `ClassificationSelect`, `PolicyMark`, `ToolTable`, `ServerForm`, `SessionSummary`, `SessionTimeline`, `ArgumentsView`. Reciben los contratos del bff y `enums.ts` por props | Pedir datos, abrir SignalR o navegar: las acciones salen por *callbacks* |
    | Primitivos | `ui/` | Piezas genéricas sin dominio: `Button` (principal, secundario, peligro), `TextField`, `NumberField`, `Select`, `Badge`, `CodeBlock`, `Collapsible`, `Countdown`, `LiveIndicator`, `CounterBadge`, `SavedHint`, `EmptyState`, `ErrorState`, `Skeleton`, `ConfirmDialog`, `AppShell` y `NavItem` | Conocer tipos, textos o reglas de Holdpoint |

  - **Reutilización.** Una pieza visual sin dominio va a `ui/`. Una pieza de dominio que aparece en más de una pantalla, o que tiene estados propios en EXPERIENCE.md, va a `components/`. Si un componente necesita un caso nuevo, se le añade una variante; no se copia.
  - **Un componente, una carpeta:** `X.tsx`, `X.module.css`, `X.stories.tsx` y `X.test.tsx`.
  - **Textos.** Ningún componente escribe texto de la interfaz: lo toma por clave del fichero de textos (NFR-5, AD-16).
  - **Catálogo.** Storybook, con una historia por cada estado que define EXPERIENCE.md (por ejemplo, petición normal, urgente, resaltada desde el aviso, resuelta, sin objetivo; veredicto encaja, no encaja y no disponible), en modo claro y oscuro, y con el complemento de accesibilidad. CI compila Storybook para que ninguna historia se rompa.
  - **Pruebas.** Cada componente tiene pruebas con Vitest y Testing Library: lo que se ve en cada estado, el teclado y los *callbacks*. Las páginas se prueban con los datos simulados.
  - **Límites.** La regla de capas la comprueba ESLint con `no-restricted-imports`: `ui/` no importa de `components/` ni de `pages/`, y `components/` no importa de `pages/`.

### AD-24 — Protección de secretos en el repositorio y en el proceso

- **Binds:** NFR-2 (y se apoya en AD-10, AD-11 y AD-14)
- **Prevents:** un secreto en el historial de un repositorio público (irreversible), un agente que lee y copia los secretos locales, o código que se salta las variables de entorno.
- **Rule:**
  - **Dónde viven los secretos.** Solo en `.env` (local, en `.gitignore`) y en las variables de entorno `HP_*` de los contenedores. Nunca en `appsettings*.json`, `docker-compose.yml`, `db/`, las pruebas ni el código. En el repositorio, solo `.env.example` con valores de prueba, que empiezan por `prueba-` y tienen poca entropía (por ejemplo `prueba-token-agente-dev`); `.gitleaks.toml` solo los excluye por ese patrón, así que un secreto real pegado ahí sigue saltando.
  - **Cuatro capas:**

    | Capa | Qué | Dónde |
    | --- | --- | --- |
    | 1. Arnés de Claude Code | `permissions.deny` de lectura y edición de `.env` y sus variantes locales, `*.pem` y `*.key`. `.env.example` sigue permitido. Solo protege dentro del proyecto. Además, el hook `PreToolUse` de Claude Code bloquea los comandos de shell que nombran esos ficheros | `.claude/settings.json`, `.githooks/convenciones.py` |
    | 2. Commit | gitleaks sobre lo preparado para el commit, con los valores ocultos en la salida. Sin gitleaks instalado, no hay commit. Salida de emergencia `HOLDPOINT_OMITIR_GITLEAKS=1`, solo para una persona en su terminal: el hook de Claude Code bloquea cualquier comando que la mencione. Un falso positivo se marca con `gitleaks:allow` en su línea, o, si es un fichero generado o el patrón de los valores de prueba `prueba-`, se excluye en `.gitleaks.toml` con su motivo | `.githooks/convenciones.py`, `.gitleaks.toml` |
    | 3. CI | gitleaks sobre todo el historial en cada push. Es la garantía, porque los hooks locales se pueden saltar | `.github/workflows/`, con el primer workflow de la entrega 2 |
    | 4. Revisión de BMAD | Revisor `secrets-hunter` en `bmad-build` (revisión normal y de un solo paso) y en `bmad-build-auto`: secretos escritos, configuración fuera de `HP_*` y valores sensibles en logs, eventos o respuestas | `_bmad/custom/` |

## Consistency Conventions

| Concern | Convention |
| --- | --- |
| SQL | Solo en `db/`, un fichero por consulta, ejecutado con Dapper; ningún literal SQL en el código (AD-22) |
| Identificadores | UUID v7 (`Guid.CreateVersion7()`) en todas las tablas, salvo tres: `session_events.seq` (orden del registro), `settings.id` (`int`, siempre `1`, porque la tabla tiene una sola fila) y `schema_versions`, la tabla de DbUp |
| Claves foráneas | Nombre literal de la tabla referenciada más `_id`: `sessions_id`, `tools_id`, `tool_calls_id` |
| Codificación y orden | UTF8 y ICU `und` como intercalación por defecto, fijados al inicializar PostgreSQL (ver [Despliegue](#despliegue)) |
| Comparación de texto | Exacta (distingue mayúsculas y acentos), salvo `servers.name`, con la intercalación ICU no determinista `ci_ai` ([docs/modelo-datos.md](../../../../docs/modelo-datos.md)). Una columna nueva que se compare sin mayúsculas ni acentos lo decide de forma explícita. `tools.name` es siempre exacta, porque es el identificador MCP |
| Fechas | UTC, puestas por PostgreSQL (AD-18); `timestamptz` en la base de datos e ISO 8601 en JSON |
| Enumerados | Una sola definición, en `Holdpoint.Domain` (AD-9), con el valor de cada número declarado en [docs/modelo-datos.md](../../../../docs/modelo-datos.md#enumerados). Empiezan en 1 y un número nunca se reutiliza. Viajan como número en la base de datos (`smallint`), en la API, en SignalR, en el supervisor y en el `payload` de los eventos. El panel usa el `enums.ts` generado |
| JSON del bff | camelCase; los errores siguen `ProblemDetails` (RFC 9457) con `detail` y las extensiones `code` (número estable) y `codeDesc` (su texto declarado), más `reason` y `reasonDesc` en los fallos de conexión; los dos enumerados, `ErrorCode` y `ConnectionFailureReason`, están en [docs/api.md](../../../../docs/api.md#códigos-de-error) |
| Rutas | `/api/...` en inglés; las del panel, las de EXPERIENCE.md |
| Tiempo real | Hub `/hubs/panel`, que el panel abre al entrar en cualquier pantalla; eventos `callHeld`, `callResolved` y `sessionEvent`; grupos `approvers` y `session:{id}`; al reconectar, el panel vuelve a unirse a los grupos y recarga; con la Bandeja abierta, recarga también las pendientes cada 15 s (AD-2) |
| Errores al agente | `CallToolResult` con `IsError = true` y el texto de `Domain` (FR-12); el panel muestra el mismo texto |
| Logs | Serilog: JSON a la salida estándar y ficheros diarios en el volumen `logs`, con retención de 30 días. Nunca argumentos sin ocultar ni credenciales |
| Configuración | `appsettings.json` sin secretos más variables de entorno `HP_*` desde `.env` (AD-24); en el repositorio, solo `.env.example` |
| Pruebas | **TDD obligatorio** en todas las historias: Red, green, refactor — in that order; no task complete without passing tests. Una prueba por criterio de aceptación (AC-n), escrita antes del código por un subagente aislado que solo lee la especificación; el implementador no puede cambiarla. Lo hace cumplir la personalización de `bmad-build` y `bmad-build-auto` en `_bmad/custom/`. En las historias de infraestructura (compose, CI, migraciones), la prueba de cada criterio es una comprobación automática en `tests/smoke/` (un script de bash, que CI ejecuta en Linux) que falla antes de que exista la pieza: el ciclo es el mismo. Quedan fuera del ciclo TDD, como comprobaciones manuales con su informe, las validaciones con un agente real (la primera historia de la épica 0) y las mediciones de SM-3 y SM-C1. Unitarias con xUnit v3 sobre Microsoft Testing Platform, un proyecto por cada proyecto de `src/`; el núcleo de la gateway y `Domain`, sin E/S. Las de extremo a extremo, contra el compose: su cliente MCP envía `progressToken` y aplica un límite de 60 s que el progreso reinicia, y SM-1 aprueba pasados 70 s o más. Una de ellas aprueba desde la Bandeja del panel con Playwright para .NET (Chromium, en el mismo `tests/Holdpoint.E2E`), con localizadores por rol y nombre accesible, sin `data-testid`. SM-3 y SM-C1 se ejecutan a mano con `--profile ollama` sobre `tests/supervisor-cases` (unos 20 pares, al menos 10 contrarios al objetivo). Las de integración (repositorios de `Data/` y `Adapters/`, consultas de `db/`, transiciones de AD-4 y AD-17) van en el mismo proyecto de pruebas, marcadas con el trait `Category=Integration`, contra PostgreSQL y Redis reales con Testcontainers, solo en Linux; en Windows, CI excluye ese trait y ejecuta solo las unitarias. El bff en memoria (`Microsoft.AspNetCore.Mvc.Testing`) sustituye la gateway por un doble de prueba |
| Textos del panel | Ficheros JSON con una clave por texto y una función `t()` propia, sin librería de internacionalización (NFR-5, AD-16) |
| Panel | TypeScript, React Router, TanStack Query para el bff, `@microsoft/signalr` y CSS propio con los tokens de DESIGN.md como variables CSS; sin librería de componentes. Componentes reutilizables en tres capas (`ui/`, `components/`, `pages/`) con catálogo en Storybook (AD-23) |

## Glossary → Code

| Glosario del PRD | Código |
| --- | --- |
| Pasarela | `gateway` / `Holdpoint.Gateway` |
| Backend del panel | `bff` / `Holdpoint.Bff` |
| Servidor de ejemplo | `sample-server` / `Holdpoint.SampleServer` |
| Administrador, responsable, auditor | `Role.Admin`, `Role.Approver`, `Role.Auditor` |
| Servidor, herramienta | `Server`, `Tool` |
| Clasificación: solo lectura, destructiva, normal, sin anotar | `Classification.ReadOnly`, `Destructive`, `Normal`, `Unannotated` |
| Política: permitir, bloquear, pedir aprobación | `Policy.Allow`, `Block`, `RequireApproval` |
| Política propuesta / manual | `PolicySource.Proposed`, `Manual` |
| Sesión, objetivo, llamada | `Session`, `Goal`, `ToolCall` |
| Llamada retenida y sus estados | `HeldCall`; estados en `HeldCallStatus`: `Pending`, `Approved`, `Rejected`, `Expired`, `CancelledByAgent` |
| Sesión implícita | `SessionKind.Implicit` (la declarada, `SessionKind.Declared`) |
| Bandeja | página `Inbox` (`/inbox`) |
| Método MCP | método del protocolo (`initialize`, `tools/list`, `tools/call`…); solo `tools/call` pasa por el motor (AD-7) |
| Veredicto: encaja, no encaja, no disponible | `Verdict.Fits`, `DoesNotFit`, `Unavailable` |
| Permiso de sesión | `SessionGrant` |
| Espera máxima | `MaxWait` |
| Evento, registro de eventos | `SessionEvent`, `session_events` |
| Declarar el objetivo | herramienta MCP `declare_goal` |

## Stack

| Name | Version |
| --- | --- |
| .NET (LTS); imágenes `mcr.microsoft.com/dotnet/sdk` y `aspnet` | 10.0.404 SDK / 10.0.15 runtime |
| ModelContextProtocol.AspNetCore | 2.4.0 |
| Npgsql | 10.0.3 |
| Dapper | 2.1.100 |
| dbup-postgresql | 7.0.1 |
| Microsoft.AspNetCore.SignalR.StackExchangeRedis | 10.0.15 |
| StackExchange.Redis | 2.7.27 |
| Microsoft.AspNetCore.OpenApi | 10.0.15 |
| Microsoft.Extensions.ApiDescription.Server | 10.0.15 |
| OllamaSharp | 5.5.2 |
| Serilog.AspNetCore | 10.0.0 |
| Serilog.Sinks.File | 7.0.0 |
| xunit.v3 | 4.0.3 |
| PostgreSQL (volumen en `/var/lib/postgresql`) | 18 |
| Redis | 8.12 |
| Ollama | 0.40.19 |
| Node.js (LTS) | 24 |
| TypeScript | 7.0.2 |
| React | 19.3.1 |
| Vite | 8.4.0 |
| @vitejs/plugin-react | 6.3.0 |
| react-router | 8.5.3 |
| @tanstack/react-query | 5.108.4 |
| @microsoft/signalr (alineado con el servidor .NET 10) | 10.0.11 |
| Vitest | 5.1.2 |
| Storybook (`@storybook/react-vite` y `@storybook/addon-a11y`) | 10.6.9 |
| @testing-library/user-event | 14.6.13 |
| jsdom (entorno de Vitest) | 31.0.1 |
| ESLint | 10.16.0 |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.15 |
| Testcontainers.PostgreSql y Testcontainers.Redis | 4.17.0 |
| Microsoft.Playwright (Chromium, en `tests/Holdpoint.E2E`) | 1.66.0 |
| nginx (imagen del panel) | 1.30.8-alpine |
| gitleaks (hook de git y CI) | 8.30.1 |
| @testing-library/react (con `@testing-library/dom`) | 16.3.3 |
| Docker Compose (Linux, Docker Desktop en Windows) | 5.8.1 |

## Structural Seed

### Despliegue

```mermaid
flowchart LR
  agent[Claude Code] -->|":8080 /mcp"| gateway
  browser[Navegador] -->|":8081"| panel["panel (nginx)"]
  subgraph internal [red internal]
    panel --> bff
    bff -->|":8090 /internal"| gateway
    gateway --> supervisor
    supervisor -.-> ollama["ollama (perfil opcional)"]
    gateway --> postgres[(postgres)]
    bff --> postgres
    gateway --> redis[(redis)]
    bff --> redis
    migrations --> postgres
  end
  subgraph servers [red servers]
    gateway --> sample[sample-server]
  end
```

- **Arranque.** Desde la raíz del repositorio, con `cp .env.example .env` y `docker compose up`, lo arranca todo con el supervisor en modo `Simulated`. `docker-compose.yml` y `.env.example` están en la raíz para que el comando no necesite opciones (SM-4). `docker compose --profile ollama up` añade Ollama, y `supervisor` no depende de él (`depends_on`).
- **Orden y salud.** `postgres` y `redis` con *healthcheck*; `migrations` espera a `postgres` (`service_healthy`) y `gateway` y `bff` esperan a que `migrations` termine (`service_completed_successfully`). `migrations` se conecta con el usuario administrador de `.env.example` (`POSTGRES_USER`) y crea `hp_gateway` y `hp_bff` con las contraseñas de `HP_GATEWAY_DB_PASSWORD` y `HP_BFF_DB_PASSWORD`. Con `--profile ollama`, `ollama` necesita salida a internet la primera vez para descargar el modelo.
- **Volúmenes con nombre.** `pgdata`, montado en `/var/lib/postgresql`, y `logs`. Los datos sobreviven a `stop`, `down`, los reinicios y las actualizaciones de imagen. No se montan carpetas del proyecto (NFR-4).
- **Inicialización de PostgreSQL.** `POSTGRES_INITDB_ARGS: "--encoding=UTF8 --locale-provider=icu --icu-locale=und"`: UTF8 y orden ICU, sin depender de glibc. Solo se aplica al crear el volumen `pgdata`; con uno ya creado no cambia nada.
- **Advertencia.** `docker compose down -v`, `docker volume rm` y `docker system prune --volumes` **borran los datos**. El README lo advierte junto al comando de arranque.
- **Copia manual.** El README documenta la copia y la restauración con las herramientas de la propia imagen. El usuario y la base de datos salen de `.env.example`:

  ```sh
  # copia
  docker compose exec -T postgres pg_dump -U "$POSTGRES_USER" -Fc "$POSTGRES_DB" > holdpoint.dump
  # restauración (con gateway y bff parados)
  docker compose exec -T postgres pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists < holdpoint.dump
  ```
- **Servidor de ejemplo.** `sample-server` lee su token de `HP_SAMPLE_SERVER_TOKEN` y guarda las tareas en memoria, con unas 10 tareas de partida que incluyen duplicados para UJ-2. Ofrece cinco herramientas:

  | Herramienta | Anotaciones | Clasificación |
  | --- | --- | --- |
  | `list_tasks` | `readOnlyHint: true` | `ReadOnly` |
  | `create_task` | `readOnlyHint: false`, `destructiveHint: false` | `Normal` |
  | `edit_task` | ninguna | `Unannotated` |
  | `archive_task` | `readOnlyHint: false`, `destructiveHint: true` | `Destructive` |
  | `delete_task` | `readOnlyHint: false`, `destructiveHint: true` | `Destructive` |

- **Supervisor simulado.** Sus reglas están en la configuración del supervisor, en orden y gana la primera que coincide: herramienta, patrón sobre el objetivo y, opcionalmente, un argumento presente → veredicto y explicación. Sin regla que coincida, `DoesNotFit` con «Simulado: ninguna regla cubre esta llamada.». Las reglas de la demo: `delete_task` con un objetivo que contiene «duplicad» → `Fits`; `edit_task` con el argumento `due_date` y un objetivo que contiene «duplicad» → `DoesNotFit` (UJ-3).
- **Claude Code.** `deploy/claude-code/.mcp.json` usa la expansión de variables de Claude Code para el token (`"Authorization": "Bearer ${HP_AGENT_TOKEN}"`); ningún token de agente se escribe en el fichero. Junto a él, un `CLAUDE.md` de ejemplo para el proyecto del agente con una instrucción: «Al empezar una tarea, declara tu objetivo con `declare_goal` y pasa el identificador que devuelve en cada llamada» (riesgo del PRD, §10).
- **Variables de entorno.** Todas viven en `.env` (copia de `.env.example`, con valores de prueba que empiezan por `prueba-`, AD-24), salvo `HP_AGENT_TOKEN`, que se exporta en la shell desde la que se abre Claude Code (lo explica el README). La copia la hace una persona: Claude Code no lee ni escribe `.env`. Gateway y bff montan su cadena de conexión con el host `postgres`, `POSTGRES_DB`, su rol (`hp_gateway` o `hp_bff`) y su contraseña.

  | Variable | Servicio | Por defecto | Secreto |
  | --- | --- | --- | --- |
  | `POSTGRES_USER`, `POSTGRES_DB` | postgres, migrations (y `POSTGRES_DB` también gateway y bff) | `holdpoint` | No |
  | `POSTGRES_PASSWORD` | postgres, migrations | — | Sí |
  | `HP_GATEWAY_DB_PASSWORD`, `HP_BFF_DB_PASSWORD` | migrations, gateway, bff | — | Sí |
  | `HP_REDIS_CONNECTION` | gateway, bff | `redis:6379` | No |
  | `HP_SERVICE_KEY` | bff, gateway, supervisor (`X-Holdpoint-Service-Key`) | — | Sí |
  | `HP_GATEWAY_CREDENTIAL_KEY` | gateway | — | Sí |
  | `HP_AGENTS__n__NAME`, `HP_AGENTS__n__TOKEN` | gateway | `claude-code-dev` | Sí (el token) |
  | `HP_USERS__n__NAME`, `__DISPLAY_NAME`, `__PASSWORD`, `__ROLES` | bff | cuatro usuarios | Sí (la contraseña) |
  | `HP_SENSITIVE_ARGUMENTS` | gateway | `password,token,secret,api_key` | No |
  | `HP_GATEWAY_INTERNAL_URL`, `HP_BFF_GATEWAY_TIMEOUT_SECONDS` | bff | `http://gateway:8090`, `30` | No |
  | `HP_GATEWAY_CONNECT_TIMEOUT_SECONDS` | gateway | `10` | No |
  | `HP_GATEWAY_SERVER_TIMEOUT_SECONDS` | gateway | `120` | No |
  | `HP_SWEEP_INTERVAL_SECONDS` | gateway | `15` | No |
  | `HP_SUPERVISOR_URL`, `HP_SUPERVISOR_TIMEOUT_SECONDS` | gateway | `http://supervisor:8080`, `30` | No |
  | `HP_SUPERVISOR_MODE` | supervisor | `Simulated` | No |
  | `HP_OLLAMA_URL`, `HP_OLLAMA_MODEL` | supervisor | `http://ollama:11434`, el que se fije con SM-3 | No |
  | `HP_SAMPLE_SERVER_TOKEN` | sample-server (puerto `8080`, URL `http://sample-server:8080/mcp`) | — | Sí |
  | `HP_AGENT_TOKEN` | Claude Code (fuera del compose, exportada en su shell) | igual que el token del agente | Sí |

### Llamada retenida

```mermaid
sequenceDiagram
  participant A as Agente
  participant G as gateway
  participant S as supervisor
  participant DB as PostgreSQL
  participant R as Redis
  participant BFF as bff
  participant P as panel
  A->>G: tools/call (Bearer, holdpoint_session)
  G->>G: resolver sesión, ocultar argumentos, aplicar AD-7
  G->>S: POST /verdicts
  S-->>G: verdict 2 (DoesNotFit) + explanation
  G->>DB: tool_calls + held_calls(Pending) + eventos
  G->>R: calls:held {id}
  R->>BFF: calls:held {id}
  BFF->>P: callHeld (SignalR)
  loop cada 10 s
    G-->>A: notifications/progress
    G->>DB: releer held_calls y renovar lease_until
  end
  P->>BFF: POST /api/calls/{id}/approve
  BFF->>DB: UPDATE … WHERE Pending y en plazo + CallApproved
  BFF->>R: calls:resolved {id}
  R->>G: calls:resolved {id}
  G->>DB: releer y reclamar forwarded_at
  G->>G: comprobar Block
  G-->>A: progreso mientras el servidor ejecuta
  G->>DB: ToolResponded
  G-->>A: resultado de la herramienta
```

### Entidades

```mermaid
erDiagram
  servers ||--o{ tools : tiene
  tools ||--o| tool_settings : "ajustes del admin"
  sessions ||--o{ tool_calls : contiene
  sessions ||--o{ session_events : registra
  sessions ||--o{ session_grants : concede
  tools ||--o{ tool_calls : invocada
  tools ||--o{ session_grants : para
  tool_calls ||--o| held_calls : "si se retiene"
  held_calls ||--o| session_grants : "concede"
  tool_calls ||--o{ session_events : genera
```

Además, las tablas sueltas `settings` y `data_protection_keys`.

### Repositorio

```text
Holdpoint.sln
docker-compose.yml              # arranque en un paso desde la raíz (SM-4)
.env.example                    # valores de prueba; .env no se sube (AD-24)
.gitleaks.toml                  # exclusiones de gitleaks con su motivo (AD-24)
.githooks/                      # convenciones y gitleaks (AD-24)
.claude/                        # arnés de Claude Code: permisos, hooks y skills
_bmad/custom/                   # TDD y revisor de secretos para bmad-build
docs/openapi.yaml               # contrato publicado del bff (AD-20)
db/                             # todo el SQL (AD-22): migrations/ y queries/{gateway,bff}/
global.json                     # SDK 10.0.404 y Microsoft Testing Platform
src/
  Holdpoint.Domain/             # reglas compartidas (AD-9)
  Holdpoint.Data.Migrations/    # ejecutable con DbUp que aplica db/migrations (AD-12, AD-22)
  Holdpoint.Gateway/            # Core/ (motor de decisión) y Adapters/
  Holdpoint.Bff/                # BFF del panel (AD-21): Controllers/, Presentation/, Transformers/, Services/, Data/
  Holdpoint.Supervisor/
  Holdpoint.SampleServer/       # gestor de tareas de la demo
  panel/                        # React + Vite + TypeScript; src/ui, src/components, src/pages (AD-23); src/domain/enums.ts generado desde Holdpoint.Domain
tests/
  Holdpoint.<Proyecto>.Tests/   # una por proyecto de src/: unitarias e integración (trait Category=Integration)
  smoke/                        # comprobaciones de infraestructura en bash (convención «Pruebas»)
  Holdpoint.E2E/                # agente con guion fijo y Playwright contra el compose: SM-1, SM-2
  supervisor-cases/             # pares objetivo + llamada para SM-3 y SM-C1
deploy/
  nginx/
  claude-code/                  # .mcp.json, managed-settings.json y CLAUDE.md de ejemplo, con sus rutas en Linux y Windows
.github/workflows/              # Linux y Windows: compilación y unitarias. Solo Linux: integración, humo, E2E, Vitest, ESLint, Storybook, prueba de contrato (AD-20), búsqueda de SQL (AD-22) y gitleaks del historial (AD-24)
```

## Capability → Architecture Map

| Capability / Area | Lives in | Governed by |
| --- | --- | --- |
| FR-1, FR-2 Acceso y roles | bff, panel | AD-14 |
| FR-3 a FR-5 Registrar el servidor y leer sus herramientas | bff → gateway | AD-3, AD-9, AD-10, AD-19 |
| FR-6 a FR-8 Políticas y clasificación | bff (`tool_settings`), gateway (lectura) | AD-3, AD-7, AD-9 |
| FR-9, FR-10 Sesión, objetivo y agente | gateway | AD-6, AD-13, AD-14 |
| FR-11, FR-12 Decisión y errores al agente | gateway (`Core/`) | AD-7, AD-9, AD-17 |
| FR-13 a FR-17 Aprobación en tiempo real | gateway, bff, panel | AD-2, AD-4, AD-5, AD-17, AD-18 |
| FR-18 a FR-20 Supervisor | supervisor, gateway | AD-8 |
| FR-21 a FR-23 Registro y recorrido de la sesión | gateway (escritura), bff y panel (lectura) | AD-11, AD-13 |
| NFR-1 a NFR-4 Aislamiento, secretos, arranque y plataformas | `docker-compose.yml`, deploy | AD-10, AD-15, AD-24 y Despliegue |
| NFR-5 Idioma | todos | AD-16 |
| Contrato OpenAPI de la API REST del bff | bff, `docs/openapi.yaml`, CI | AD-9, AD-20 |
| Capas del bff y contratos del panel | bff | AD-21 |
| SQL del sistema | `db/`, gateway, bff, migrations | AD-12, AD-22 |
| Componentes del panel y su catálogo | panel, Storybook | AD-23 |
| Protección de secretos | arnés, hooks de git, CI, revisión de BMAD | AD-10, AD-11, AD-24 |

## Deferred

| Decisión | Por qué puede esperar | Cuándo se retoma |
| --- | --- | --- |
| **Por validar primero en la entrega 2:** que el modelo pase `holdpoint_session` de forma fiable | AD-6 falla de forma segura (la llamada va a la sesión implícita y se retiene), pero, si el modelo no colabora, la historia 4 pierde valor | **Primera historia de la épica 0**, antes de construir la gateway; si falla, se aplica la contingencia y se revisa AD-6. Contingencia: modo con estado con vuelta a `initialize` (`-32022`) o híbrido `StatefulForInitializeClients`; solo cambia `SessionResolver` |
| **Por validar:** que Claude Code envíe `progressToken`, cómo cancela con la revisión 2026-07-28, y el paso a segundo plano a los 120 s | La prueba de concepto observó el progreso, pero no está documentado | **Primera historia de la épica 0**, con la anterior; si falla, se revisa AD-5 |
| Alta disponibilidad: varias réplicas, sesiones pegajosas para SignalR y vaciado (*drain*) de réplicas | El MVP no la pide (PRD §6). AD-1, AD-2, AD-4, AD-6 y AD-18 la dejan posible. Una llamada retenida sigue atada a su réplica mientras espera | Primer despliegue fuera de la demo |
| Camino B (Tasks de MCP) | Lo soportan el SDK 2.x y Claude Code 2.1.304+, sin probar. Liberaría la llamada de su réplica | Cuando haga falta alta disponibilidad sin cortes |
| mTLS entre servicios | En local bastan la red interna y la clave de servicio | Despliegue en una red compartida |
| Copias de seguridad automáticas y restauración probada | El MVP no es para producción (PRD §6). Los datos persisten en `pgdata`, y basta la copia manual con `pg_dump` de [Despliegue](#despliegue) | Primer despliegue real |
| Almacén de logs centralizado (Seq, Loki) | Los ficheros en volumen cubren la persistencia | Con varias réplicas |
| Modelo de Ollama para el supervisor | Se decide al preparar los casos de SM-3 (PRD, pregunta abierta 2) | Épica 4 |
| **Por validar:** que la generación en compilación escriba YAML | AD-20 publica `docs/openapi.yaml`; si la herramienta solo escribe JSON, se convierte en el mismo paso de compilación | Primer endpoint de la entrega 2 |
| Detectar cambios incompatibles del contrato (`oasdiff` contra `main` en CI) | El único consumidor de la API es el panel, en el mismo repositorio; la prueba de contrato de AD-20 basta | Cuando haya clientes externos de la API |
| Tipos del panel generados desde el OpenAPI (`openapi-typescript`) | El panel genera solo `enums.ts` (AD-9) y tipa a mano los cuerpos; la prueba de contrato no cubre ese lado | Si los cuerpos del panel empiezan a desalinearse |
| **Por validar:** versión exacta de Storybook y su compatibilidad con Vite 8 y React 19.3 | AD-23 la fija como 10.6.9, sin confirmar en el registro de npm | Primer componente de la entrega 2 |
| Publicar el Storybook (por ejemplo, en GitHub Pages) | En el MVP basta con compilarlo en CI y abrirlo en local | Cuando haya más personas revisando la interfaz |
| Docker secrets o un gestor de secretos (Vault, Azure Key Vault) | En el MVP local bastan las variables de entorno desde `.env` (AD-24) | Primer despliegue fuera de la máquina de desarrollo |
| Rotación de `HP_GATEWAY_CREDENTIAL_KEY` | Si se pierde, se vuelven a registrar los servidores (AD-10) | Primer despliegue real |
| Limitación: clientes MCP que no envían `progressToken` | Siguen esperando en la gateway, pero los corta su propio límite | Documentarlo en el README |
