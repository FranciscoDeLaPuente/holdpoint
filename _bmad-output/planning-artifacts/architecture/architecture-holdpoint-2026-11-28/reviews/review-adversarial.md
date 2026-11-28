---
title: 'Revisión adversarial del Architecture Spine de Holdpoint'
reviewed: ../ARCHITECTURE-SPINE.md
companions: [../../../../../../docs/modelo-datos.md, ../../../../../../docs/api.md]
prd: ../../../prds/prd-holdpoint-2026-11-26/prd.md
date: '2026-11-28'
method: 'Pares de piezas un nivel por debajo que cumplen cada AD al pie de la letra y aun así no encajan'
---

# Revisión adversarial — Architecture Spine de Holdpoint

## Veredicto

El spine fija bien la autoridad (PostgreSQL), la transición condicionada de AD-4 y el único camino de espera, pero deja sin dueño lo que pasa **después** de `Approved` y **alrededor** del reloj: dos equipos que cumplen AD-2, AD-4 y AD-5 al pie de la letra pueden reenviar dos veces una llamada destructiva, aprobar una llamada ya caducada, dejar llamadas `InProgress` para siempre o mostrar al responsable un objetivo distinto del que evaluó el supervisor. Hay que cerrar seis huecos graves antes de las épicas; el resto son ajustes de redacción.

Restricciones respetadas en las propuestas: no se añade alcance (FR-1 a FR-23), se mantiene Redis como timbre y PostgreSQL como autoridad, sesión MCP con estado, camino A y supervisor como servicio. Las reglas valen con una réplica y no impiden varias.

## Cómo leer cada hueco

- **Piezas:** los dos equipos (o historias) que se construyen por separado.
- **Escenario:** la secuencia concreta que rompe el sistema.
- **Por qué cumple los AD:** qué dice el texto actual que ambos respetan.
- **Regla propuesta:** texto exacto para un AD nuevo o para endurecer uno existente.

Gravedad: **Crítica** (ejecuta una acción no autorizada, la ejecuta dos veces o pierde una decisión), **Alta** (estado inconsistente visible o registro falso), **Media** (divergencia entre equipos que se detecta en integración).

---

## Huecos críticos y altos

### H-1. Doble reenvío de una llamada aprobada (Crítica)

- **Piezas:** en la gateway, el manejador del aviso `holdpoint:calls:resolved` (adaptador Redis) y el bucle de progreso de 10 s (AD-5), escritos como dos caminos que «vuelven a leer `held_calls`».
- **Escenario:** el responsable aprueba `delete_task`. Llega el aviso de Redis y, en el mismo instante, vence el tick de 10 s. Los dos caminos leen `status = Approved` y los dos reenvían al servidor: la tarea se borra dos veces (o la segunda llamada borra otra, si el servidor interpreta los argumentos de forma relativa). Con varias réplicas el riesgo crece: todas reciben el aviso, y una implementación ingenua que «busca la llamada por id» en la base de datos y no en sus conexiones reenvía desde una réplica que no tiene al agente.
- **Por qué cumple los AD:** AD-2 pide releer la fila al recibir el aviso; AD-5 pide releer en cada tick; AD-4 solo protege la transición `Pending → final`, no lo que viene después. Nada dice quién reenvía ni cuántas veces.
- **Regla propuesta (nuevo AD-17 «Reenvío único tras aprobar»):**
  > Cada llamada retenida tiene en la gateway un único *esperador*, ligado a la conexión del agente que la hizo. El aviso de Redis y el tick de progreso solo despiertan a ese esperador; nunca reenvían ni escriben. Una réplica ignora los avisos de llamadas que no espera en memoria. Antes de reenviar una llamada `Approved`, el esperador la reclama con `UPDATE tool_calls SET forwarded_at = now() WHERE id = @id AND forwarded_at IS NULL`; solo reenvía si afecta a una fila. Una llamada se reenvía al servidor como máximo una vez.

  Requiere la columna `tool_calls.forwarded_at timestamptz null` en el modelo de datos (también la usan las llamadas directas).

### H-2. Pérdida del resultado y efecto a medias tras aprobar (Crítica)

- **Piezas:** el esperador de la gateway (H-1) y el adaptador MCP hacia los servidores.
- **Escenario A (efecto a medias):** tras aprobar, la gateway reenvía usando el `CancellationToken` de la petición del agente (`HttpContext.RequestAborted`, lo natural en ASP.NET). El agente corta a mitad de la ejecución: se aborta la petición al servidor, el borrado puede haberse aplicado o no, y no queda `ToolResponded`. El auditor no puede saber qué pasó (FR-23).
- **Escenario B (corte del agente durante la ejecución):** tras aprobar, el servidor tarda 70 s. Mientras esperaba la aprobación había `notifications/progress`; mientras espera al servidor, el equipo de la gateway no las envía porque AD-5 las ata a la espera de la aprobación. Claude Code corta a los 60 s: el agente recibe un error de tiempo agotado tras la decisión, contra FR-16.
- **Escenario C (agente que ya no está):** el agente corta justo antes de que la api apruebe. La gateway intenta `CancelledByAgent`, afecta a cero filas porque ganó `Approved`, y AD-4 solo dice «ninguna fila = ya estaba resuelta». Un equipo reenvía igualmente (la decisión fue aprobar), otro no (no hay a quién devolver el resultado).
- **Por qué cumple los AD:** AD-5 solo regula la espera hasta la decisión; AD-13 pide guardar `ToolResponded` pero no dice qué hacer si el agente ya no está; AD-5 incluso fija que el `HttpClient` hacia los servidores no tenga límite menor que la espera máxima, lo que mezcla las dos esperas.
- **Regla propuesta (endurecer AD-5 y AD-13):**
  > **Tras la decisión.** Si el agente ya no está conectado cuando la llamada pasa a `Approved`, la gateway no la reenvía: `tool_calls.outcome = 'NotDelivered'` y evento `CallAbandoned` con `actor = system`. Si el agente sigue conectado, la gateway reenvía y sigue enviando `notifications/progress` cada 10 s hasta devolver el resultado. Una vez reenviada, la petición al servidor usa un token propio, independiente de la conexión del agente, con un tiempo máximo `HP_GATEWAY_SERVER_TIMEOUT` (60 s por defecto); si el agente corta durante la ejecución, la gateway la termina igualmente y guarda `ToolResponded`. Un tiempo agotado hacia el servidor es `server_unavailable`. Esta regla sustituye a «el `HttpClient` hacia los servidores no tiene un límite de tiempo menor que la espera máxima».

  Añade `NotDelivered` a `tool_calls.outcome` y `CallAbandoned` a los tipos de `session_events` (no es alcance nuevo: es el cierre del estado de FR-14 y FR-17).

### H-3. Aprobar una llamada ya caducada, y relojes de tres contenedores (Crítica)

- **Piezas:** la api (`POST /api/calls/{id}/approve`) y el temporizador de caducidad de la gateway (AD-5).
- **Escenario:** `expires_at` = 12:05:00, calculado con el reloj del contenedor de la gateway. El temporizador de la gateway se basa en su reloj; el barrido corre cada N s. A las 12:05:03, antes de que el temporizador o el barrido escriban `Expired`, el responsable pulsa «Aprobar» (la Bandeja, con el reloj del navegador, aún muestra «0:02»). El `UPDATE … WHERE status = 'Pending'` de la api afecta a una fila: gana `Approved` sobre una llamada vencida. El agente recibe el resultado pasado el plazo, y el auditor ve una aprobación posterior a la espera máxima. Con Docker Desktop en Windows (NFR-4) la deriva de reloj entre contenedores tras suspender el portátil es habitual, y empeora el caso en ambos sentidos: la gateway puede caducar antes de que el panel muestre cero.
- **Por qué cumple los AD:** AD-4 condiciona solo por `status`; AD-5 dice «al vencer el plazo, la gateway aplica `Expired`» sin decir con qué reloj; las convenciones dicen «UTC», no «de qué máquina».
- **Regla propuesta (endurecer AD-4 y AD-5):**
  > **Un solo reloj.** Toda marca de tiempo de negocio (`held_at`, `expires_at`, `decided_at`, `occurred_at`, `received_at`, `completed_at`) la pone PostgreSQL (`clock_timestamp()`), nunca el reloj de un servicio. `expires_at` se calcula en el propio `INSERT` como `clock_timestamp() + make_interval(mins => settings.max_wait_minutes)`, leyendo `settings` en la misma sentencia.
  > **El plazo entra en la condición.** `Approved` y `Rejected` usan `WHERE id = @id AND status = 'Pending' AND expires_at > clock_timestamp()`. `Expired` usa `WHERE id = @id AND status = 'Pending' AND expires_at <= clock_timestamp()`. `CancelledByAgent` usa solo `status = 'Pending'`. Si la aprobación o el rechazo no afectan a ninguna fila porque el plazo venció, la api responde `409 already_resolved` con `status: expired`, aunque la gateway aún no haya escrito `Expired`.
  > El tiempo restante que muestran la Bandeja y el mensaje de progreso se calcula con `expires_at` y la hora del servidor que devuelve la respuesta (`serverTime` en `HeldCall`), no con el reloj del navegador.

### H-4. Réplica de la gateway muerta: llamadas aprobables que nadie espera y filas `InProgress` eternas (Alta)

- **Piezas:** la api (Bandeja y aprobación) y el barrido de la gateway (AD-5).
- **Escenario:** la gateway se reinicia (OOM, `docker compose restart`, actualización) con tres llamadas `Pending`. La conexión de los agentes murió con ella. Hasta que venza `expires_at` (hasta 30 min, FR-16), las tres siguen en la Bandeja como aprobables. El responsable aprueba una: AD-4 la marca `Approved`, se inserta el permiso de sesión, el panel muestra «Aprobada»… y nadie la reenvía. Además, todas las llamadas que estaban en el paso del supervisor (hasta 30 s) o reenviándose quedan con `tool_calls.outcome = 'InProgress'` para siempre: el barrido solo mira `held_calls`. El resumen de la sesión (FR-22) y el recorrido (FR-23) muestran llamadas que nunca terminan. «Al arrancar» el barrido de una réplica tampoco puede distinguir las llamadas de otra réplica viva de las de una muerta.
- **Por qué cumple los AD:** AD-1 permite la espera en memoria; AD-5 solo barre `Pending` vencidas; AD-4 deja que la api apruebe cualquier `Pending`.
- **Regla propuesta (nuevo AD-18 «Arrendamiento de la espera»):**
  > La gateway que espera una llamada renueva `held_calls.lease_until = clock_timestamp() + interval '30 seconds'` en cada tick de progreso, y lo fija al retenerla. La api solo puede aprobar o rechazar si además `lease_until > clock_timestamp()`; si no, responde `409 already_resolved` con `status: cancelledByAgent`. El barrido de cualquier réplica pasa a `CancelledByAgent` las `Pending` con `lease_until` vencido y a `Expired` las que tengan `expires_at` vencido (si se cumplen las dos, gana `Expired`). El mismo barrido cierra toda `tool_calls` con `outcome = 'InProgress'` y `received_at` anterior a `supervisor_timeout + server_timeout + 60 s` que no tenga una `held_calls` `Pending` con arrendamiento vivo: `outcome = 'NotDelivered'` y evento `CallAbandoned`. `GET /api/calls?status=pending` excluye las llamadas con arrendamiento vencido.

### H-5. Permiso de sesión: aprobación que falla por la clave única y llamadas simultáneas (Alta)

- **Piezas:** la api (aprobación con `sessionGrant`) y el motor de decisión de la gateway (AD-7, lectura de `session_grants`).
- **Escenario A (aprobación rota):** el agente lanza en paralelo (MCP lo permite) dos `edit_task` en la misma sesión; las dos quedan retenidas. Dos responsables aprueban una cada uno con «permitir el resto de la sesión». La segunda transacción viola el índice único (`session_id`, `tool_id`) de `session_grants` y hace `ROLLBACK`: también se deshace su `Approved`, la api devuelve un `500`, la llamada sigue `Pending` y el responsable no entiende nada. FR-14 dice que la segunda decisión solo pierde si es sobre la misma llamada.
- **Escenario B (qué cubre el permiso):** con la primera aprobada con permiso, la segunda sigue `Pending`. El equipo de la gateway la reevalúa en el siguiente tick («ahora hay permiso») y la reenvía sin responsable; el de la api la deja en la Bandeja. Y una tercera llamada que llega mientras se confirma la transacción de la api puede leer la tabla antes o después del `COMMIT`.
- **Por qué cumple los AD:** AD-4 solo dice que el permiso se inserta en la misma transacción que `Approved`; AD-7 dice que se lee en cada llamada; FR-15 habla de «las siguientes llamadas» sin definir «siguiente».
- **Regla propuesta (endurecer AD-4 y AD-7):**
  > El permiso de sesión se inserta con `INSERT … ON CONFLICT (session_id, tool_id) DO NOTHING`: si ya existe, la aprobación sigue siendo válida y `held_calls.session_grant` guarda lo que pidió el responsable. El permiso solo afecta a las llamadas que la gateway decide después del `COMMIT` que lo creó. Una llamada ya retenida nunca se reevalúa: solo sale de `Pending` por una decisión, la caducidad o la cancelación. El motor lee la política, la clasificación, el permiso y el objetivo en una sola consulta (H-6).

### H-6. Lo que ve el responsable no es lo que se evaluó: objetivo y política leídos a mitad de un cambio (Alta)

- **Piezas:** la gateway (motor y supervisor) y la api (proyección `HeldCall` y resumen de sesión).
- **Escenario A (objetivo):** el agente llama a `delete_task` y, mientras el supervisor tarda 20 s, llama en paralelo a `declare_goal` con otro objetivo. El supervisor dio «encaja» con el objetivo viejo. `tool_calls` no guarda el objetivo, así que la api arma `HeldCall.goal` con `sessions.current_goal`: la Bandeja muestra «encaja» junto a un objetivo con el que no encaja. El responsable aprueba con un contexto falso (rompe el trabajo del responsable del PRD §2.1 y UJ-2).
- **Escenario B (política leída a trozos):** el motor lee `tools.derived_classification` en una consulta y `tool_settings` en otra (dos repositorios, lo natural en una arquitectura hexagonal). Entre ambas, el administrador cambia la clasificación de `editar_tarea` a normal y la política a bloquear en dos `PUT` seguidos: la llamada se decide con una combinación que nunca existió.
- **Escenario C (cambio mientras espera):** una llamada queda retenida con «pedir aprobación»; el administrador, ante un incidente, pone la herramienta en «bloquear». El responsable, sin saberlo, aprueba: la gateway reenvía a una herramienta bloqueada. La api, además, puede mostrar `HeldCall.policy` como la política actual (calculada con `Domain`) y no la aplicada.
- **Por qué cumple los AD:** AD-7 dice «sin caché, en cada llamada», no «en una lectura»; nada fija qué objetivo y qué política se muestran.
- **Regla propuesta (endurecer AD-7 y AD-13):**
  > El motor lee en **una sola sentencia SQL** la herramienta, sus ajustes, el permiso de sesión y `sessions.current_goal`, y guarda en `tool_calls` lo que usó: `classification_applied`, `policy_applied`, `policy_source`, `session_grant_applied` y `goal_applied` (nueva columna). El supervisor recibe exactamente `goal_applied`. La api muestra siempre los valores `*_applied` de la llamada, nunca los actuales. Antes de reenviar una llamada `Approved`, la gateway vuelve a leer la política efectiva: si es `Block`, no la reenvía, devuelve `blocked_by_policy` y `outcome = 'Blocked'`. Ningún otro cambio de política o clasificación afecta a una llamada ya retenida.

### H-7. Orden de los eventos entre dos servicios y fronteras de transacción (Alta)

- **Piezas:** la gateway y la api insertando en `session_events`; el panel recorriendo la sesión (FR-23).
- **Escenario A:** la api inserta `CallApproved` con `occurred_at` de su reloj; la gateway inserta `ToolResponded` con el suyo, que va 2 s atrasado. Orden por `occurred_at`, luego `id`: el auditor ve la respuesta de la herramienta antes de la aprobación. Los UUID v7 tampoco ayudan: cada proceso los genera con su reloj. Si `occurred_at` se rellena con `now()` de PostgreSQL, todos los eventos de una transacción comparten hora (es la hora de inicio de la transacción) y el desempate por `id` v7 depende otra vez del reloj de la aplicación.
- **Escenario B:** AD-13 exige «cambio de estado y evento juntos», pero no dice cuándo se crea `tool_calls`. Un equipo la crea al recibir la llamada (`CallReceived` antes del supervisor); otro, como el diagrama de secuencia, solo tras el veredicto. En el segundo, si la gateway muere durante los 30 s del supervisor no queda rastro de la llamada; en el primero queda `InProgress` (H-4).
- **Por qué cumple los AD:** el modelo de datos fija el orden por `occurred_at` e `id`, ambos dependientes del reloj del escritor.
- **Regla propuesta (endurecer AD-13 y el modelo de datos):**
  > `session_events` tiene una columna `seq bigint generated always as identity`. El orden de una sesión es `seq`; `occurred_at` (con `clock_timestamp()`, H-3) solo se muestra. La gateway guarda cada llamada en dos transacciones fijas: **T1**, al recibirla y antes del supervisor: `tool_calls` (`InProgress`) y `CallReceived`; **T2**, al decidir: `PolicyApplied`, `VerdictIssued` y, según el caso, `held_calls` + `CallHeld`, o el resultado. El aviso de Redis se publica después del `COMMIT` de T2. El panel de la sesión en curso, al recibir `sessionEvent`, pide los eventos con `seq` mayor que el último que tiene (`GET /api/sessions/{id}/events?afterSeq=`), en lugar de insertar el evento recibido.

---

## Huecos medios

### H-8. El panel puede retroceder un estado final y perder llamadas nuevas

- **Piezas:** la api (dos suscripciones de Redis → dos eventos SignalR) y el panel (caché de TanStack Query).
- **Escenario:** una llamada se retiene y se rechaza en menos de un segundo (o el `callHeld` se reintenta). El panel recibe `callResolved` y después `callHeld` con el estado leído antes; muestra de nuevo «Pendiente» una llamada rechazada. Y si la gateway muere entre el `COMMIT` y el `PUBLISH`, la llamada nunca llega a la Bandeja mientras SignalR siga conectado: AD-2 solo recarga al reconectar, y FR-13 pide 2 s.
- **Regla propuesta (endurecer AD-2):**
  > La api envía siempre la fila releída en el momento de enviarla, sea cual sea el canal. El panel fusiona por `id` y nunca sustituye un estado final por `Pending`. Además de recargar al reconectar, el panel vuelve a pedir `GET /api/calls?status=pending` cada 15 s mientras la Bandeja está abierta, para que la pérdida de un aviso no dure más de ese intervalo.

### H-9. Nombres de herramientas repetidos entre servidores, y `declare_goal`

- **Piezas:** el alta y la relectura (FR-3, FR-5) y el enrutado de `tools/call` en la gateway.
- **Escenario:** el MVP admite varios servidores (FR-5). Dos servidores declaran `list_tasks`, o uno declara `declare_goal`. La gateway ofrece los nombres «tal cual» (api.md) y la unicidad del modelo es (`server_id`, `name`): un equipo enruta al primero que encuentra, otro falla. El agente no puede elegir.
- **Regla propuesta (endurecer AD-7):**
  > El nombre de una herramienta activa es único entre todos los servidores, y `declare_goal` está reservado. Si el alta o la relectura traen un nombre que ya usa otra herramienta activa o el reservado, la operación falla entera con `409 tool_name_conflict` y no guarda nada (misma atomicidad que AD-10). Índice único parcial en `tools (name) WHERE is_active`.

### H-10. Formato de la credencial hacia el servidor y datos de prueba que nadie puede sembrar

- **Piezas:** la gateway (adaptador MCP saliente), `sample-server` y `migrations`.
- **Escenario A:** el equipo de la gateway envía la credencial como `Authorization: Bearer`; el de `sample-server` la espera en `X-Api-Key`. Todo cumple AD-10 y no conecta.
- **Escenario B:** NFR-3 pide arrancar «con datos de prueba», incluido el servidor de ejemplo registrado. `servers` solo lo escribe la gateway (AD-3) y la credencial se cifra con una clave que solo tiene la gateway (AD-10), pero los datos de prueba se siembran naturalmente en `migrations`: o viola AD-3 y AD-10, o siembra la credencial en claro.
- **Regla propuesta (endurecer AD-10 y AD-12):**
  > La gateway envía la credencial del servidor como `Authorization: Bearer <credencial>` en cada petición MCP; `sample-server` la valida así. Se cifra con AES-256-GCM, con un byte de versión y el nonce delante del texto cifrado; todas las réplicas comparten `HP_GATEWAY_CREDENTIAL_KEY`. `migrations` solo crea esquema y la fila de `settings`. Los datos de prueba de las tablas de la gateway (el servidor de ejemplo y sus herramientas) los da de alta la propia gateway al arrancar, por el mismo camino que FR-3, si `HP_SEED_SAMPLE_SERVER=true` y no existe un servidor con ese nombre.

### H-11. Ocultación: forma indefinida y fugas antes de la entrada

- **Piezas:** `Holdpoint.Domain` (función de ocultación), el pipeline del SDK de MCP y Serilog.
- **Escenario A:** un equipo oculta solo las claves de primer nivel con comparación exacta; el otro, recursivo y sin distinguir mayúsculas. `{"config": {"apiKey": "..."}}` queda visible en un sitio y oculto en otro. AD-9 pone la función en `Domain` «porque la aplican igual gateway y api», pero la api nunca oculta (recibe los datos ya ocultos) y la lista de nombres solo está en la configuración de la gateway.
- **Escenario B:** el registro de peticiones de ASP.NET o los logs de depuración del SDK de MCP escriben el cuerpo JSON-RPC con los argumentos originales antes de que el código de la gateway los toque. AD-11 se cumple («en cuanto recibe la llamada») y el secreto está en el volumen `logs` 30 días.
- **Regla propuesta (endurecer AD-11):**
  > La ocultación recorre los argumentos de forma recursiva (objetos y arreglos) y compara cada clave sin distinguir mayúsculas y quitando `_` y `-`, contra la lista configurada; reemplaza el valor completo, sea del tipo que sea, por la cadena `"••••••"`. La función vive en `Domain` con la lista como parámetro. En la gateway no se registra nunca el cuerpo de las peticiones HTTP ni de los mensajes JSON-RPC: el registro de peticiones de ASP.NET queda sin cuerpo y la categoría `ModelContextProtocol` se fija como mínimo en `Information`. `ToolResponded.content` se guarda tal cual (el MVP no inspecciona respuestas, PRD §6).

### H-12. Errores al agente sin tabla completa y textos duplicados en el panel

- **Piezas:** la gateway (construcción del `CallToolResult`) y el panel (detalle de sesión).
- **Escenario:** el servidor devuelve un error JSON-RPC (no un `CallToolResult` con `isError`), un `HTTP 500` o la herramienta ya está retirada. Un equipo lo convierte en `server_unavailable`; otro lo propaga como error de protocolo, que el agente no trata como error de herramienta (FR-12). Además `expired` usa `{maxWait}`, que un equipo toma de `settings` actual y otro del plazo de la llamada. El panel «muestra el mismo texto», pero sus textos viven en su JSON y los del agente en `Domain`: dos copias que divergen.
- **Regla propuesta (endurecer AD-9 y la convención «Errores al agente»):**
  > Toda respuesta a `tools/call` de una herramienta de servidor es un `CallToolResult`; la gateway nunca devuelve un error JSON-RPC salvo por petición mal formada o sin autenticar. Tabla única: política `Block` → `blocked_by_policy`; `Rejected` → `rejected`/`rejected_no_reason`; `Expired` → `expired`, con `{maxWait}` = `expires_at − held_at` de esa llamada; sin conexión, tiempo agotado, HTTP no 2xx, error JSON-RPC del servidor o herramienta inactiva → `server_unavailable`. Un `CallToolResult` del servidor con `isError: true` se devuelve tal cual. La gateway guarda el texto ya compuesto en `ErrorReturned.payload.message`, y el panel muestra ese campo, sin componerlo.

### H-13. Qué es «el agente corta la conexión»

- **Piezas:** el esperador de la gateway y el transporte Streamable HTTP del SDK.
- **Escenario:** Claude Code puede cancelar una petición con `notifications/cancelled` sin cerrar la sesión, o cerrar solo el flujo SSE y reanudarlo con `Last-Event-ID`. Un equipo solo vigila `RequestAborted` (no ve la cancelación por mensaje y la llamada sigue aprobable); otro activa el almacén de eventos del SDK para permitir reanudar, y la llamada se cancela y luego «revive» en otro flujo.
- **Regla propuesta (endurecer AD-5):**
  > La llamada pasa a `CancelledByAgent` cuando se aborta la petición HTTP que la lleva o cuando llega `notifications/cancelled` con su `requestId`, lo que ocurra antes. La gateway no configura almacén de eventos ni reanudación de flujos: un flujo cortado no se recupera.

### H-14. AD-3 se apoya en la disciplina, no en la base de datos

- **Piezas:** los `DbContext` de gateway y api.
- **Escenario:** la api mapea `servers` con todas las columnas «para leer» y un desarrollador serializa la entidad: `credential_encrypted` sale en una respuesta. O la api escribe `tool_calls.outcome = 'Rejected'` «por comodidad» al rechazar. Ambas cosas compilan y cumplen la letra si nadie revisa.
- **Regla propuesta (endurecer AD-3 y AD-12):**
  > Cada servicio se conecta con su propio rol de PostgreSQL (`hp_gateway`, `hp_api`), creado por `migrations`, con `GRANT` que reproducen exactamente la tabla de propiedad: `INSERT/UPDATE` solo en sus tablas, `UPDATE (status, decided_by, decided_at, rejection_reason, session_grant)` en `held_calls` para la api, `INSERT` (sin `UPDATE` ni `DELETE`) en `session_events` para ambos, y sin `SELECT` sobre `servers.credential_encrypted` para `hp_api`.

---

## Inconsistencias de redacción

- **AD-3** dice «hay dos excepciones, y son las únicas» y lista tres viñetas; la tercera (`tool_settings` frente a `tools`) no es una excepción. La fila de `settings` la crea `migrations`, que no es su escritor: debe figurar como excepción explícita (o como parte de H-14).
- **AD-5**, «Sin límite propio del cliente», mezcla la espera del agente con la llamada al servidor; queda sustituida por H-2.
- **AD-9** justifica que la ocultación esté en `Domain` porque la aplican gateway y api, pero solo la aplica la gateway (H-11). O se quita de la lista, o se justifica por las pruebas.
- **El diagrama de la llamada retenida** escribe `tool_calls` tras el veredicto, contra la T1 de H-7.
- **modelo-datos.md** no dice quién escribe `tool_calls.outcome` y `completed_at` en cada final (debe ser siempre la gateway, también tras `Rejected`) ni define `completed_at` cuando el agente ya no está (con H-2: hora de cierre, con `outcome = NotDelivered`).
- **`HeldCall.goal`** en api.md debe ser `goal_applied` (H-6), y `HeldCall` necesita `serverTime` (H-3).
- **El barrido** no tiene periodo fijado; propuesta: cada 15 s, coherente con el arrendamiento de 30 s (H-4).

## Resumen de cambios propuestos al modelo de datos

| Tabla | Cambio | Hueco |
| --- | --- | --- |
| `tool_calls` | `forwarded_at timestamptz null`, `goal_applied text null`; `outcome` añade `NotDelivered` | H-1, H-2, H-6 |
| `held_calls` | `lease_until timestamptz`; índice (`status`, `lease_until`) | H-4 |
| `session_events` | `seq bigint identity`; tipo `CallAbandoned`; orden por `seq` | H-2, H-7 |
| `tools` | índice único parcial `(name) WHERE is_active` | H-9 |
| Todas | marcas de tiempo con `clock_timestamp()` de PostgreSQL | H-3 |
