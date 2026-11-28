---
title: 'Revisión con lista de comprobación — Architecture Spine de Holdpoint'
reviewed: ../ARCHITECTURE-SPINE.md
companions: [../../../../../docs/modelo-datos.md, ../../../../../docs/api.md]
date: '2026-11-28'
verdict: 'Aprobable con correcciones'
---

# Revisión con lista de comprobación — Architecture Spine de Holdpoint

## Veredicto

El spine es sólido y conciso: fija bien los puntos de divergencia del núcleo (máquina de estados de la llamada retenida, un escritor por tabla, ocultación única a la entrada, sesión = `Mcp-Session-Id`, motor en `Gateway.Core`). Antes de pasar a épicas hay que cerrar cinco huecos: la superficie `/internal` de la gateway queda expuesta en el puerto publicado, el arranque con datos de prueba no está decidido, el contrato de Redis no dice quién publica cada canal, el orden de los eventos no es determinista y hay tres contratos con huecos que dos piezas resolverían distinto. Ninguno obliga a cambiar el paradigma; todos se corrigen con una regla o una fila de tabla.

Lo ya decidido (servicios distribuidos con una réplica, Redis como timbre, sesión MCP con estado, camino A, idioma, sin librería de componentes, sin alcance nuevo) no se cuestiona.

## Resultado por criterio

| Criterio | Resultado | Resumen |
| --- | --- | --- |
| Fija los puntos reales de divergencia | Parcial | Faltan: publicador de cada canal de Redis, orden de eventos, nombres de herramientas expuestas con varios servidores, siembra de datos de prueba |
| La Rule de cada AD se puede hacer cumplir | Mayoritariamente sí | AD-3 solo se apoya en convención (DbContexts); AD-15 la contradice el diseño de `/internal`; AD-5 tiene una regla confusa sobre el `HttpClient` |
| Deferred sin riesgo de divergencia | Sí, con un matiz | Ninguna entrada hace divergir piezas; la revalidación del `progressToken` es un riesgo de producto que conviene adelantar |
| Cobertura FR-1 a FR-23, NFR-1 a NFR-5 | Completa en el mapa | NFR-3 (arranque con datos de prueba) está mapeado, pero sin decisión detrás |
| Dimensiones decididas, aplazadas o abiertas | Parcial | Entorno operativo: siembra, copias de seguridad, pérdida o rotación de claves, formato de los resúmenes de contraseña/token y salud de los servicios no aparecen en ningún sitio |
| Conciso, con decisiones y no justificaciones | Sí | Apenas hay justificación fuera de «Prevents» y «Por qué puede esperar». Detalle menor en AD-3 (ver H-9) |

## Hallazgos principales

### H-1 — Alta: `/internal` de la gateway queda en el puerto publicado

- **Problema.** AD-15 publica `gateway:8080` para `/mcp`, y [docs/api.md](../../../../../docs/api.md#gateway-para-la-api) sitúa `POST /internal/servers` y `/refresh` en la propia gateway. Nada separa los dos en puertos distintos, así que `/internal` es alcanzable desde el host. AD-14 dice que la clave de servicio vale «solo dentro de la red interna», pero eso no se cumple, y el valor de `HP_*` de `.env.example` es público. Un agente en el host (el mismo Claude Code) podría registrar servidores saltándose el rol de administrador. Contradice NFR-1 en espíritu y la propia Rule de AD-15.
- **Corrección.** En AD-15: «La gateway escucha en dos endpoints de Kestrel: `:8080` solo con `/mcp` (publicado) y `:8090` solo con `/internal/*` (red `internal`, sin publicar). Una petición a `/internal` por `:8080` devuelve `404`». Añadir `:8090` a docs/api.md y una comprobación en la prueba de SM-2.

### H-2 — Alta: el arranque con datos de prueba (NFR-3, SM-4) no está decidido

- **Problema.** El Structural Seed dice que `docker compose up` arranca «con los datos de prueba», pero ningún AD ni convención dice qué datos son ni quién los crea. El caso crítico es el servidor de ejemplo: si se siembra ya registrado, solo la gateway puede hacerlo, porque es la única dueña de `servers` (AD-3) y la única con `HP_GATEWAY_CREDENTIAL_KEY` (AD-10); `migrations` no puede insertarlo cifrado. Si no se siembra, la demo empieza registrándolo a mano (UJ-1). Tampoco se dice de dónde saca `sample-server` la credencial que valida. Dos historias (despliegue y registro de servidores) lo resolverán de forma distinta.
- **Corrección.** Añadir un AD-17 «Arranque y datos de prueba» o una fila en Consistency Conventions: (a) usuarios y agentes de prueba en `appsettings` + `.env.example` (ya en AD-14); (b) el servidor de ejemplo **no** se siembra: se registra en la demo (UJ-1), o bien lo siembra la gateway al arrancar si `HP_SEED_SAMPLE_SERVER=true`, de forma idempotente por `name`; elegir una; (c) `sample-server` lee su credencial de `HP_SAMPLE_SERVER_TOKEN`, el mismo valor que usa el alta; (d) sin sesiones de ejemplo sembradas (la sesión de SM-5 se genera en la demo).

### H-3 — Media: el contrato de Redis no fija quién publica cada canal

- **Problema.** AD-2 fija canales y cuerpo, pero no el publicador. Casos que quedan al criterio de cada historia: la caducidad, la cancelación y el barrido (gateway) deben publicar `calls:resolved` para que la bandeja quite la llamada (FR-16, FR-17); `CallApproved`/`CallRejected` los inserta la api, y no se dice si la api publica `sessions:event` para ellos (si no, la vista «Sesión en curso» no se entera). Tampoco se dice qué hace una réplica de gateway con un `calls:resolved` de una llamada que no tiene abierta (ignorarlo).
- **Corrección.** Tabla en AD-2: canal → publica → escucha. `calls:held`: gateway → api. `calls:resolved`: quien hace la transición de AD-4 (api o gateway, incluido el barrido) → api y gateway; la gateway ignora los `id` que no espera. `sessions:event`: quien inserta el evento (api o gateway) → api. Regla general: «quien hace el `COMMIT` publica».

### H-4 — Media: el orden de los eventos no es determinista (FR-23)

- **Problema.** [modelo-datos.md](../../../../../docs/modelo-datos.md#session_events) ordena por `occurred_at` y después por `id`. No se dice quién pone `occurred_at` (reloj de la aplicación o `now()` de PostgreSQL). Si es `now()`, todos los eventos de una transacción (`CallReceived`, `PolicyApplied`, `VerdictIssued`, `CallHeld`) comparten marca y el desempate cae en el `id`; `Guid.CreateVersion7()` solo tiene precisión de milisegundo y la parte aleatoria no es monótona dentro del mismo milisegundo. El recorrido paso a paso puede salir desordenado según cómo lo implemente cada servicio.
- **Corrección.** Añadir `seq bigint generated always as identity` a `session_events`, ordenar siempre por `seq` y fijar en Consistency Conventions: «`occurred_at` lo pone la aplicación con `TimeProvider` (UTC); el orden lo da `seq`».

### H-5 — Media: tres contratos con huecos que dos piezas resolverían distinto

- **Nombres de herramientas con varios servidores.** [docs/api.md](../../../../../docs/api.md#mcp-de-la-gateway) expone las herramientas de todos los servidores «con su nombre tal cual», y `tools` solo es único por (`server_id`, `name`). Con dos servidores que declaren la misma herramienta (o una que se llame `declare_goal`), la gateway no sabe a cuál enrutar y el panel no sabe cuál mostrar. El PRD admite varios servidores (FR-5, «fuera de alcance»). **Corrección:** regla en AD-7 o AD-16: «el nombre expuesto es el del servidor; un alta o una relectura que traiga un nombre ya expuesto por otro servidor, o `declare_goal`, falla con `422 tool_name_conflict`» (o bien prefijo `<server>__<tool>`; elegir una).
- **Veredicto del supervisor en snake_case.** AD-8 y `POST /verdicts` usan `does_not_fit`, mientras Consistency Conventions fija camelCase en JSON (`doesNotFit`, como en `HeldCall`). **Corrección:** `fits | doesNotFit` en AD-8 y docs/api.md.
- **Permiso de sesión duplicado.** `session_grants` es único por (`session_id`, `tool_id`). Aprobar con permiso una segunda llamada retenida de la misma herramienta en la misma sesión (dos llamadas retenidas a la vez es posible) viola la restricción y aborta la transacción de `Approved`: la aprobación falla. **Corrección:** en AD-4, «el permiso se inserta con `ON CONFLICT (session_id, tool_id) DO NOTHING`».

## Hallazgos secundarios

### H-6 — Baja: AD-3 se puede hacer cumplir mejor

La regla de un escritor por tabla depende solo de que cada `DbContext` tenga «sus» tablas (AD-12), y la api necesita leer tablas que no escribe con el mismo `DbContext`. **Corrección:** un rol de PostgreSQL por servicio (`hp_gateway`, `hp_api`) con `GRANT` de escritura solo en sus tablas y en las columnas de la excepción de `held_calls`, creado por `migrations`. Además, fija la «vista o proyección» de `servers` de modelo-datos.md: una vista `servers_public` sin `credential_encrypted`, sin `SELECT` de la api sobre la tabla.

### H-7 — Baja: llamada aprobada que nunca se reenvía

Si la gateway se reinicia entre el `Approved` de la api y el reenvío, la fila queda en `Approved` y `tool_calls.outcome` en `InProgress` para siempre; el barrido solo mira `Pending`. **Corrección:** en el barrido de arranque de AD-5, pasar a `CancelledByAgent` el `outcome` de las `tool_calls` en `InProgress` sin conexión abierta (o un `outcome` `Abandoned`), con su evento.

### H-8 — Baja: regla confusa en AD-5

«El `HttpClient` hacia los servidores MCP no tiene un límite de tiempo menor que la espera máxima» no tiene relación con la espera, que ocurre en la gateway antes de reenviar. **Corrección:** quitarla o sustituirla por un límite explícito del reenvío (por ejemplo 60 s → `server_unavailable`). Si lo que se quería fijar es que el servidor web de la gateway no corte la respuesta abierta, decir eso: «Kestrel y el transporte MCP sin límite de petición menor que la espera máxima de 30 min».

### H-9 — Baja: precisión en AD-3

Dice «dos excepciones, y son las únicas» y enumera tres viñetas; la tercera (`tool_settings` frente a `tools`) no es una excepción. Moverla fuera de la lista.

### H-10 — Baja: errores al agente sin código

Faltan textos de `Domain` para una herramienta inexistente o retirada (`is_active = false`, FR-5) y para una petición a la gateway con sesión MCP desconocida. Añadir `tool_not_found` a la tabla de docs/api.md.

### H-11 — Baja: `progressToken` sin revalidar

Que Claude Code envíe `progressToken` y que el progreso reinicie su límite de 60 s sostiene FR-16 entero. Está bien aplazado como revalidación, pero conviene que sea la primera historia técnica de la épica de aprobación (una prueba de humo de SM-1), no «la primera prueba E2E».

## Entorno operativo

| Dimensión | Estado | Comentario |
| --- | --- | --- |
| Despliegue y entornos | Decidido (compose) / abierto (desarrollo) | Solo existe el entorno compose. No se dice cómo se ejecuta en desarrollo fuera de compose (proxy de Vite hacia la api, `ASPNETCORE_ENVIRONMENT` del compose y por tanto el `Secure` de la cookie). Basta una línea |
| Operaciones (salud, orden de arranque) | Parcial | `migrations` antes de gateway/api está fijado. Faltan healthchecks de `postgres` y `redis` y `depends_on` con condición; una línea en Structural Seed |
| CI | Decidido en el seed | `.github/workflows` con compilación y unitarias en Linux y Windows, E2E en Linux. Correcto |
| Logs | Decidido | Serilog JSON, volumen `logs`, 30 días, sin argumentos sin ocultar. Correcto |
| Copias de seguridad | **Ausente** | Ni decidido ni aplazado. Para el MVP basta añadir a Deferred: «Copias de `pgdata`: no en el MVP; demo local desechable» |
| Secretos y claves | Parcial | Decidido: `.env` + `.env.example`, clave de cifrado solo en la gateway, clave de servicio, claves de Data Protection en Redis. Falta: (a) formato del resumen de contraseñas y tokens en la configuración (p. ej. `PasswordHasher` de ASP.NET para usuarios y SHA-256 en hex para tokens de agente), que `.env.example`, api y gateway deben compartir; (b) qué pasa si se pierde o cambia `HP_GATEWAY_CREDENTIAL_KEY` (las credenciales quedan ilegibles: hay que volver a registrar); (c) que las claves de Data Protection en Redis contradicen «Redis solo avisa» (aceptable, pero decirlo en AD-2) |
| Arranque con datos de prueba | **Abierto** | Ver H-2 |

## Cobertura del PRD

Todas las FR y NFR aparecen en el Capability Map con un AD que las gobierna. Observaciones:

- **FR-5:** la relectura no fija si se envía `notifications/tools/list_changed` a las sesiones abiertas. Con sesiones con estado, sin ese aviso el agente no ve las herramientas nuevas hasta reconectar. Decidirlo (sí o no) en una línea.
- **FR-4/UJ-1:** los nombres de las herramientas del servidor de ejemplo pasan a inglés (`list_tasks`, `delete_task`, `edit_task`) por AD-16, distintos del PRD (`listar_tareas`…). Es una decisión válida; solo conviene que las historias usen los nombres del spine.
- **NFR-3:** mapeado, pero sin decisión detrás (H-2).
- **PRD, pregunta abierta 4 (límite de la sesión):** resuelta por AD-6. Falta una línea sobre la vida de la sesión: al reiniciar la gateway o caducar la sesión del SDK, el cliente crea un `Mcp-Session-Id` nuevo, y con él una sesión de Holdpoint nueva, sin objetivo ni permisos de sesión. Es coherente con FR-11; basta decirlo para que nadie intente «recuperar» la sesión.

## Concisión

El documento cumple: las Rules son decisiones, no razonamientos, y las justificaciones se limitan a «Prevents» y a la columna de Deferred. No hay alcance nuevo fuera de las cinco historias. Las correcciones propuestas añaden filas o frases, no secciones nuevas, salvo el AD-17 opcional de H-2.
