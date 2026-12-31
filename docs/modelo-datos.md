# Modelo de datos

Detalle del modelo de datos de Holdpoint para el MVP. Las reglas que lo gobiernan están en el [documento de arquitectura](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md), y este documento las cita por su `AD-n`. Los nombres van en inglés (AD-16), con su equivalencia en el glosario del PRD en [Glossary → Code](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#glossary--code).

Base de datos: PostgreSQL 18. Las convenciones valen para todas las tablas:
- Identificadores UUID v7 (`uuid`), salvo tres excepciones: `session_events.seq` (`bigint`, da el orden del registro), `settings.id` (`int`, siempre `1`, porque es una tabla de una sola fila) y `schema_versions`, la tabla con la que DbUp anota las migraciones aplicadas (AD-22).
- Codificación UTF8, que admite cualquier alfabeto, y orden por defecto con ICU `und` (raíz de Unicode, sin idioma concreto): no depende de la versión de glibc del contenedor y ordena bien nombres de varios alfabetos. Se fija al crear la base de datos (ver Despliegue en el [documento de arquitectura](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#despliegue)).
- Comparación de texto exacta, que distingue mayúsculas y acentos (la intercalación por defecto), salvo en `servers.name`, que usa la intercalación `ci_ai`: ICU no determinista, `CREATE COLLATION ci_ai (provider = icu, locale = 'und-u-ks-level1', deterministic = false)`, creada por la migración. Con ella, «Gestor», «gestor» y «géstor» son iguales.
- Fechas en UTC (`timestamptz`), puestas por PostgreSQL con `clock_timestamp()` (AD-18).
- Enumerados como `smallint`, con el valor de cada número declarado en [Enumerados](#enumerados) y un `CHECK` con el rango válido. Empiezan en 1: el 0 no es válido, para que un valor sin asignar no se guarde como si lo fuera.
- Claves foráneas con el nombre literal de la tabla a la que apuntan más `_id` (`sessions_id` apunta a `sessions`), y con `ON DELETE RESTRICT`: el MVP no borra servidores, herramientas ni sesiones, y el registro de eventos nunca se borra (AD-13).
- El esquema, los roles y los permisos los definen solo las migraciones SQL de `db/migrations/`, que aplica el servicio `migrations` con DbUp (AD-12, AD-22). Las consultas de cada servicio están en `db/queries/`.

Los usuarios y los agentes no están en la base de datos: vienen de la configuración (AD-14). Por eso las columnas que dicen quién hizo algo guardan su nombre como `text`:
- **Usuarios.** Los de prueba vienen de `.env.example` (`HP_USERS__n__NAME`, `__DISPLAY_NAME`, `__PASSWORD` y `__ROLES`), y el bff calcula el hash de la contraseña al arrancar. Las columnas `*_by` (`decided_by`, `granted_by`, `updated_by`) y `session_events.actor` guardan el `displayName` del usuario en el momento del hecho, como instantánea, igual que `goal_applied`. El `username` solo sirve para entrar. Los `displayName` son únicos en la configuración.
- **Agentes.** Su nombre es el `NAME` de su configuración, único entre los agentes.

En las tablas de columnas, **Nulo** dice si la columna admite `NULL`. Las columnas con valor por defecto lo indican en **Restricciones**.

## Diagrama

```mermaid
erDiagram
  servers ||--o{ tools : "servers_id"
  tools ||--o| tool_settings : "tools_id"
  sessions ||--o{ tool_calls : "sessions_id"
  tools ||--o{ tool_calls : "tools_id"
  tool_calls ||--o| held_calls : "tool_calls_id"
  sessions ||--o{ session_grants : "sessions_id"
  tools ||--o{ session_grants : "tools_id"
  held_calls ||--o| session_grants : "held_calls_id"
  sessions ||--o{ session_events : "sessions_id"
  tool_calls |o--o{ session_events : "tool_calls_id"

  servers {
    uuid id PK
    text name UK "not null, collation ci_ai"
    text url "not null"
    bytea credential_encrypted "null, AES-GCM"
    boolean has_credential "generada"
    timestamptz created_at "not null"
    timestamptz tools_read_at "not null"
  }
  tools {
    uuid id PK
    uuid servers_id FK "not null"
    text name "not null, UK con servers_id y UK parcial si is_active"
    text description "null"
    jsonb input_schema "not null"
    jsonb annotations "null"
    smallint derived_classification "not null"
    bool is_active "not null"
    timestamptz discovered_at "not null"
    timestamptz retired_at "null"
  }
  tool_settings {
    uuid tools_id PK, FK
    smallint classification_override "null"
    smallint policy_override "null"
    text updated_by "not null"
    timestamptz updated_at "not null"
  }
  settings {
    int id PK "siempre 1"
    int max_wait_minutes "not null, 1 a 30"
    text updated_by "null"
    timestamptz updated_at "not null"
  }
  sessions {
    uuid id PK
    smallint kind "not null"
    text agent_name "not null, UK parcial si Implicit"
    text current_goal "null"
    timestamptz started_at "not null"
    timestamptz last_activity_at "not null"
  }
  tool_calls {
    uuid id PK
    uuid sessions_id FK "not null"
    uuid tools_id FK "not null"
    jsonb arguments_redacted "not null"
    text goal_applied "null"
    smallint classification_applied "not null"
    smallint policy_applied "not null"
    smallint policy_source "not null"
    bool session_grant_applied "not null"
    smallint verdict "null"
    text verdict_explanation "null"
    smallint outcome "not null"
    timestamptz received_at "not null"
    timestamptz forwarded_at "null"
    timestamptz lease_until "null"
    timestamptz completed_at "null"
  }
  held_calls {
    uuid tool_calls_id PK, FK
    smallint status "not null"
    timestamptz held_at "not null"
    timestamptz expires_at "not null"
    timestamptz lease_until "not null"
    text decided_by "null"
    timestamptz decided_at "null"
    text rejection_reason "null"
    bool session_grant "not null"
  }
  session_grants {
    uuid id PK
    uuid sessions_id FK "not null, UK con tools_id"
    uuid tools_id FK "not null"
    uuid held_calls_id FK "not null"
    text granted_by "not null"
    timestamptz granted_at "not null"
  }
  session_events {
    bigint seq PK "identity"
    uuid id UK "not null"
    uuid sessions_id FK "not null"
    uuid tool_calls_id FK "null"
    smallint type "not null"
    text actor "not null"
    jsonb payload "not null"
    timestamptz occurred_at "not null"
  }
```

Además están `data_protection_keys`, del bff, para las claves de la cookie (AD-14), y `schema_versions`, de DbUp, con las migraciones aplicadas.

## Relaciones

| Relación | Cardinalidad | Clave foránea | Significado |
| --- | --- | --- | --- |
| `servers` → `tools` | 1 a 0..n | `tools.servers_id` | Herramientas que declara un servidor |
| `tools` → `tool_settings` | 1 a 0..1 | `tool_settings.tools_id` (también PK) | Ajustes del administrador; solo hay fila si cambió algo |
| `sessions` → `tool_calls` | 1 a 0..n | `tool_calls.sessions_id` | Llamadas de una sesión |
| `tools` → `tool_calls` | 1 a 0..n | `tool_calls.tools_id` | Herramienta llamada. Se conserva aunque se retire (FR-5) |
| `tool_calls` → `held_calls` | 1 a 0..1 | `held_calls.tool_calls_id` (también PK) | Solo las llamadas retenidas tienen fila |
| `sessions` → `session_grants` | 1 a 0..n | `session_grants.sessions_id` | Permisos de sesión concedidos |
| `tools` → `session_grants` | 1 a 0..n | `session_grants.tools_id` | Herramienta permitida. Como mucho un permiso por sesión y herramienta |
| `held_calls` → `session_grants` | 1 a 0..1 | `session_grants.held_calls_id` | Aprobación que concedió el permiso. Si otra aprobación ya lo había concedido, no se crea otro (AD-4) |
| `sessions` → `session_events` | 1 a 0..n | `session_events.sessions_id` | Registro de eventos de la sesión |
| `tool_calls` → `session_events` | 0..1 a 0..n | `session_events.tool_calls_id` | Eventos de una llamada. `GoalDeclared` no tiene llamada |

## Propiedad

Cada tabla tiene un único servicio escritor (AD-3), y la migración lo impone con roles de PostgreSQL (`hp_gateway`, `hp_bff`).

| Tabla | Escribe | Lee | Notas |
| --- | --- | --- | --- |
| `servers` | gateway | bff, sin `credential_encrypted` | `hp_bff` no tiene `SELECT` sobre esa columna (AD-10) |
| `tools` | gateway | bff | Lo que declara el servidor. Se actualiza al volver a leer las herramientas |
| `tool_settings` | bff | gateway | Solo hay fila si el administrador cambió algo |
| `settings` | bff | gateway | Una sola fila (`id = 1`), creada por la migración con `max_wait_minutes = 5` |
| `data_protection_keys` | bff | bff | |
| `schema_versions` | migrations | migrations | La crea DbUp con las migraciones aplicadas (AD-22). Ningún servicio la lee |
| `sessions` | gateway | bff | |
| `tool_calls` | gateway | bff | |
| `held_calls` | la gateway inserta; los dos cambian el estado | los dos | Excepción 1 de AD-3, solo con las transiciones de AD-4. El bff escribe `decided_by`, `decided_at`, `rejection_reason` y `session_grant`; la gateway escribe `lease_until` y `decided_at` al caducar o cancelar |
| `session_grants` | bff | gateway | Escritor único: el bff, con `INSERT … ON CONFLICT DO NOTHING` en la transacción de `Approved` (AD-3, AD-4) |
| `session_events` | los dos, solo insertan | bff | Excepción 2 de AD-3. El bff inserta `CallApproved` y `CallRejected`; la gateway, el resto |

## Tablas

### `servers`

Servidor MCP registrado (FR-3). No se precarga: el de ejemplo se registra en la demo (AD-10).

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `id` | `uuid` | No | PK | |
| `name` | `text` | No | UNIQUE; intercalación `ci_ai`; 100 caracteres como máximo | Nombre que da el administrador. Sin distinguir mayúsculas ni acentos, para que no haya dos servidores que solo se diferencien en eso |
| `url` | `text` | No | 2048 caracteres como máximo | URL HTTP del endpoint MCP |
| `credential_encrypted` | `bytea` | Sí | | Credencial cifrada con AES-GCM y `HP_GATEWAY_CREDENTIAL_KEY` (AD-10). `NULL` si el servidor se registró sin ella. Nunca sale de la gateway |
| `has_credential` | `boolean` | No | Generada: `credential_encrypted IS NOT NULL` | Si tiene credencial. Es lo que lee el bff, que no puede leer la columna anterior |
| `created_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | Fecha del alta |
| `tools_read_at` | `timestamptz` | No | | Última lectura de las herramientas (FR-5). Se fija en el alta, que es atómica, y se actualiza en cada relectura correcta; si la relectura falla, no cambia |

**Índices:**
- `servers_pkey` (`id`): clave primaria
- `servers_name_key` (`name`), único con `ci_ai`: nombre del servidor

### `tools`

Herramienta tal como la declara el servidor (FR-4, FR-5).

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `id` | `uuid` | No | PK | |
| `servers_id` | `uuid` | No | FK → `servers.id` | Servidor que la declara |
| `name` | `text` | No | UNIQUE (`servers_id`, `name`); UNIQUE parcial (`name`) `WHERE is_active` (AD-19) | Nombre de la herramienta en MCP |
| `description` | `text` | Sí | | Descripción que declara el servidor; MCP no la exige |
| `input_schema` | `jsonb` | No | | Esquema de entrada tal cual llega del servidor |
| `annotations` | `jsonb` | Sí | | Anotaciones tal cual llegan; `NULL` si no declara ninguna |
| `derived_classification` | `smallint` | No | Enumerado `Classification` | Calculada con `Domain` (AD-9): `Unannotated` (4) si no hay `readOnlyHint` ni `destructiveHint`; si no, `ReadOnly` (1), `Normal` (2) o `Destructive` (3) |
| `is_active` | `bool` | No | Por defecto `true`; CHECK `is_active = (retired_at IS NULL)` | `false` si el servidor ya no la ofrece. Deja de ofrecerse a los agentes, pero se conserva para el registro (FR-5) |
| `discovered_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | Cuándo se leyó por primera vez |
| `retired_at` | `timestamptz` | Sí | | Cuándo dejó de ofrecerse |

**Índices:**
- `tools_pkey` (`id`): clave primaria
- `tools_servers_id_name_key` (`servers_id`, `name`), único: herramientas de un servidor. También sirve para buscar por `servers_id`
- `tools_name_active_key` (`name`) `WHERE is_active`, único parcial: nombres de las herramientas ofrecidas (AD-19)

Al volver a leer las herramientas (FR-5), la gateway compara por `name` con las del servidor:
- **Nuevas:** se insertan sin fila en `tool_settings`, así que se les aplica la política propuesta (que no se guarda).
- **Retiradas que reaparecen:** se reactiva su fila (`is_active = true`, `retired_at = NULL`) y conservan su `tool_settings`.
- **Existentes:** se actualizan `description`, `input_schema`, `annotations` y `derived_classification`. `tool_settings` se respeta.
- **Ausentes:** se retiran (`is_active = false`, `retired_at` con la fecha).
- **Siempre:** si la relectura va bien, actualiza `servers.tools_read_at` en la misma transacción.

### `tool_settings`

Lo que el administrador cambia en una herramienta (FR-6, FR-8). Solo hay fila si cambió algo.

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `tools_id` | `uuid` | No | PK, FK → `tools.id` | |
| `classification_override` | `smallint` | Sí | Enumerado `Classification` | Clasificación corregida. Si es `NULL`, vale `derived_classification` |
| `policy_override` | `smallint` | Sí | Enumerado `Policy` | Política manual. Si es `NULL`, se aplica la propuesta, que se calcula y no se guarda (AD-7) |
| `updated_by` | `text` | No | | Administrador que hizo el último cambio |
| `updated_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |

**Índices:**
- `tool_settings_pkey` (`tools_id`): clave primaria

La clasificación y la política efectivas se calculan así:
- Clasificación efectiva = `classification_override ?? derived_classification`.
- Política efectiva = `policy_override ?? Domain.ProposedPolicy(clasificación efectiva)`.

El panel muestra «Manual» si `policy_override` tiene valor y «Propuesta» si no. Al cambiar la clasificación, la política solo cambia si no es manual (FR-8), sin necesidad de código adicional. En el MVP, una política o una clasificación manual no vuelve a `NULL`: la API no admite quitarla, y una vez manual, sigue manual.

### `settings`

Ajustes generales. Una sola fila, creada por la migración.

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `id` | `int` | No | PK; CHECK `id = 1` | Garantiza una sola fila |
| `max_wait_minutes` | `int` | No | Por defecto `5`; CHECK de 1 a 30 | Espera máxima (FR-16). Se lee al retener una llamada para fijar `expires_at` (AD-5) |
| `updated_by` | `text` | Sí | | Administrador que la cambió; `NULL` mientras siga el valor de la migración |
| `updated_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |

**Índices:**
- `settings_pkey` (`id`): clave primaria

### `sessions`

Sesión de un agente (AD-6).

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `id` | `uuid` | No | PK | Es el `holdpoint_session` que devuelve `declare_goal` |
| `kind` | `smallint` | No | Enumerado `SessionKind` | `Declared` (1) la crea `declare_goal`; `Implicit` (2) es la sesión sin objetivo del agente |
| `agent_name` | `text` | No | UNIQUE parcial (`agent_name`) `WHERE kind = 2` (`Implicit`) | Agente autenticado por su token (FR-10). Una sesión implícita por agente. `SessionResolver` solo acepta identificadores de sesiones `Declared` del mismo agente |
| `current_goal` | `text` | Sí | CHECK `(kind = 1) = (current_goal IS NOT NULL)`, con 1 = `Declared`; 1000 caracteres como máximo | Último objetivo declarado (FR-9). Siempre `NULL` en `Implicit` |
| `started_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |
| `last_activity_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | La actualiza la gateway en cada `declare_goal` y en cada `tools/call`. El bff la usa para calcular `isActive`: hay actividad en los últimos 15 minutos o alguna llamada en curso |

**Índices:**
- `sessions_pkey` (`id`): clave primaria
- `sessions_agent_name_implicit_key` (`agent_name`) `WHERE kind = 2`, único parcial: una sesión implícita por agente
- `sessions_last_activity_at_idx` (`last_activity_at` desc): lista de sesiones, primero la de actividad más reciente (FR-22)

### `tool_calls`

Cada llamada a una herramienta de un servidor. `declare_goal` no genera fila, solo el evento `GoalDeclared`.

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `id` | `uuid` | No | PK | |
| `sessions_id` | `uuid` | No | FK → `sessions.id` | |
| `tools_id` | `uuid` | No | FK → `tools.id` | |
| `arguments_redacted` | `jsonb` | No | | Argumentos con los sensibles ya ocultos (AD-11) y sin `holdpoint_session` |
| `goal_applied` | `text` | Sí | | Objetivo con el que se evaluó la llamada (AD-7); `NULL` en la sesión implícita. Es el que muestran la Bandeja y la Sesión |
| `classification_applied` | `smallint` | No | Enumerado `Classification` | Clasificación efectiva que usó el motor |
| `policy_applied` | `smallint` | No | Enumerado `Policy` | Política efectiva que usó el motor |
| `policy_source` | `smallint` | No | Enumerado `PolicySource` | De dónde salió la política |
| `session_grant_applied` | `bool` | No | Por defecto `false` | Si se trató como permitida por un permiso de sesión (FR-15) |
| `verdict` | `smallint` | Sí | Enumerado `Verdict` | `NULL` si no pasó por el supervisor (solo lectura o bloqueada) |
| `verdict_explanation` | `text` | Sí | CHECK `(verdict IS NULL) = (verdict_explanation IS NULL)`; 300 caracteres como máximo | Explicación del supervisor (AD-8). `Unavailable` también la lleva, con un texto de `Holdpoint.Domain` ([Supervisor](api.md#supervisor)) |
| `outcome` | `smallint` | No | Enumerado `CallOutcome`; por defecto `1` (`InProgress`) | Cómo terminó la llamada. Ver [Transiciones de `outcome`](#transiciones-de-outcome) |
| `received_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |
| `forwarded_at` | `timestamptz` | Sí | CHECK `outcome <> 2 OR forwarded_at IS NOT NULL` y CHECK `outcome <> 7 OR forwarded_at IS NOT NULL`, con 2 = `Forwarded` y 7 = `ServerUnavailable` | Reclamación antes de reenviar (AD-17): solo se reenvía si se pasa de `NULL` a un valor |
| `lease_until` | `timestamptz` | Sí | CHECK `outcome <> 1 OR lease_until IS NOT NULL`, con 1 = `InProgress` | Arrendamiento mientras la llamada está en curso (AD-18): ahora + 30 s al recibirla, renovado en cada tick mientras siga `InProgress`, también si está retenida |
| `completed_at` | `timestamptz` | Sí | CHECK `(outcome = 1) = (completed_at IS NULL)`, con 1 = `InProgress` | Cuándo terminó: el agente recibió la respuesta o el error, o la llamada se abandonó |

**Índices:**
- `tool_calls_pkey` (`id`): clave primaria
- `tool_calls_sessions_id_received_at_idx` (`sessions_id`, `received_at`): llamadas de una sesión y sus recuentos (FR-22)
- `tool_calls_lease_until_in_progress_idx` (`lease_until`) `WHERE outcome = 1`, parcial: barrido de las llamadas en curso con el arrendamiento vencido (AD-18)

#### Transiciones de `outcome`

Siempre las escribe la gateway, único escritor de `tool_calls`. `InProgress` es el valor inicial; los demás salen de él y son finales.

| Valor | Quién lo escribe | Cuándo | Eventos en la misma transacción |
| --- | --- | --- | --- |
| `InProgress` (1) | gateway | Al recibir la llamada. `lease_until` = ahora + 30 s | `CallReceived` y los de la evaluación |
| `Blocked` (3) | gateway | Política `Block` en el paso 1 del motor, o `Block` detectado al volver a comprobar antes de reenviar una aprobada (AD-17) | `ErrorReturned` con `code` 14 |
| `Forwarded` (2) | gateway | Se reenvió al servidor y el agente recibió la respuesta | `ToolResponded` |
| `Rejected` (4) | gateway | La `held_calls` pasó a `Rejected` (lo escribe el bff) y la gateway entrega el error al agente | `ErrorReturned` con `code` 15 o 16 |
| `Expired` (5) | gateway | La gateway pasa la `held_calls` a `Expired`, en la misma transacción | `CallExpired` y `ErrorReturned` con `code` 17 |
| `CancelledByAgent` (6) | gateway | El agente abandona la espera o vence `held_calls.lease_until`; en la misma transacción que la `held_calls` | `CallCancelledByAgent` |
| `ServerUnavailable` (7) | gateway | El reenvío no da un resultado del servidor (AD-17): respuesta HTTP que no es 2xx, o fallo de conexión, `HP_GATEWAY_SERVER_TIMEOUT_SECONDS` agotado o respuesta que no es un `CallToolResult` válido | `ErrorReturned` con `code` 21 (`server_http_error`, con el código HTTP en el texto) en el primer caso, y 18 (`server_unavailable`) en los demás |
| `NotDelivered` (8) | gateway | El agente ya no espera y la llamada no le llegó: aprobada sin esperador (no se reenvía), reenviada y respondida después del corte, o `tool_calls.lease_until` vencido sin `held_calls` en `Pending` | `CallAbandoned` (y antes `ToolResponded` si se llegó a reenviar) |

Barridos (AD-5, AD-18):
- **De `held_calls`.** Las `Pending` con el plazo vencido pasan a `Expired`, y las que tienen el arrendamiento vencido, a `CancelledByAgent`; si han vencido los dos, gana `CancelledByAgent` (AD-5). Su `tool_calls` se resuelve en la misma transacción.
- **De `tool_calls`.** Solo toca las `InProgress` con `lease_until` vencido cuya `held_calls` no está en `Pending` o que no tienen `held_calls`. Pasan a `NotDelivered`.

### `held_calls`

Llamada retenida (FR-13 a FR-17).

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `tool_calls_id` | `uuid` | No | PK, FK → `tool_calls.id` | |
| `status` | `smallint` | No | Enumerado `HeldCallStatus`; por defecto `1` (`Pending`) | Solo cambia de `Pending` a un estado final, con las condiciones de AD-4 |
| `held_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |
| `expires_at` | `timestamptz` | No | CHECK `expires_at > held_at` | `held_at + max_wait_minutes`, fijado al retener la llamada |
| `lease_until` | `timestamptz` | No | | Al retener, `clock_timestamp() + 30 s`. Lo renueva el esperador en cada tick (+30 s). Si vence, la llamada pasa a `CancelledByAgent` (AD-18) |
| `decided_by` | `text` | Sí | CHECK `(decided_by IS NOT NULL) = (status IN (2, 3))`, con 2 = `Approved` y 3 = `Rejected` | Responsable que aprobó o rechazó |
| `decided_at` | `timestamptz` | Sí | CHECK `(status = 1) = (decided_at IS NULL)`, con 1 = `Pending` | Cuándo dejó de estar pendiente, por decisión, caducidad o cancelación |
| `rejection_reason` | `text` | Sí | CHECK `rejection_reason IS NULL OR status = 3` (`Rejected`); 500 caracteres como máximo | Motivo opcional (FR-14). Uno vacío o solo con espacios se guarda como `NULL`, y el agente recibe el `code` 16 |
| `session_grant` | `bool` | No | Por defecto `false`; CHECK `NOT session_grant OR status = 2` (`Approved`) | Si la aprobación concedió permiso de sesión |

**Índices:**
- `held_calls_pkey` (`tool_calls_id`): clave primaria
- `held_calls_status_expires_at_idx` (`status`, `expires_at`): la Bandeja, en orden de caducidad, y el barrido (AD-5)
- `held_calls_decided_at_idx` (`decided_at`) `WHERE status <> 1`, parcial: las resueltas desde una fecha (`GET /api/calls?resolvedSince=`)

### `session_grants`

Permiso de sesión (FR-15). Lo crea la primera aprobación que lo concede.

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `id` | `uuid` | No | PK | |
| `sessions_id` | `uuid` | No | FK → `sessions.id`; UNIQUE (`sessions_id`, `tools_id`) | |
| `tools_id` | `uuid` | No | FK → `tools.id` | Herramienta permitida el resto de la sesión |
| `held_calls_id` | `uuid` | No | FK → `held_calls.tool_calls_id` | Aprobación que lo concedió |
| `granted_by` | `text` | No | | Responsable que lo concedió |
| `granted_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |

**Índices:**
- `session_grants_pkey` (`id`): clave primaria
- `session_grants_sessions_id_tools_id_key` (`sessions_id`, `tools_id`), único: un permiso por sesión y herramienta (AD-4)

### `session_events`

Registro de eventos de solo inserción (AD-13): ningún rol tiene `UPDATE` ni `DELETE` sobre esta tabla.

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `seq` | `bigint` | No | PK, `generated always as identity` | Orden del registro |
| `id` | `uuid` | No | UNIQUE | Identificador del evento, el que viaja en los avisos de Redis |
| `sessions_id` | `uuid` | No | FK → `sessions.id` | |
| `tool_calls_id` | `uuid` | Sí | FK → `tool_calls.id` | `NULL` en `GoalDeclared` |
| `type` | `smallint` | No | Enumerado `SessionEventType` | Tipo de evento; el `payload` de cada uno está en la tabla siguiente |
| `actor` | `text` | No | | Nombre del agente, `displayName` del responsable o `system`, según quién provocó el hecho (columna «`actor`» de la tabla siguiente) |
| `payload` | `jsonb` | No | Por defecto `'{}'` | Datos del evento, según su tipo. Los enumerados van como número |
| `occurred_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |

**Índices:**
- `session_events_pkey` (`seq`): clave primaria
- `session_events_id_key` (`id`), único
- `session_events_sessions_id_seq_idx` (`sessions_id`, `seq`): recorrer una sesión en orden (FR-23)

| `type` | Escribe | `actor` | `payload` |
| --- | --- | --- | --- |
| `GoalDeclared` (1) | gateway | agente | `{ goal, previousGoal }` |
| `CallReceived` (2) | gateway | agente | `{ tool, server, arguments, goal }`, con los argumentos ocultos y `goal` = `goal_applied` (`null` en la sesión implícita) |
| `PolicyApplied` (3) | gateway | `system` | `{ classification, policy, policySource, sessionGrantApplied }` |
| `VerdictIssued` (4) | gateway | `system` | `{ verdict, explanation }`, o `{ verdict: null, skipReason }`, con `VerdictSkipReason` |
| `CallHeld` (5) | gateway | `system` | `{ expiresAt }` |
| `CallApproved` (6) | bff | `displayName` del responsable | `{ sessionGrant }` |
| `CallRejected` (7) | bff | `displayName` del responsable | `{ reason }` |
| `CallExpired` (8) | gateway | `system` | `{}` |
| `CallCancelledByAgent` (9) | gateway | `system` | `{ cause }`, con `CancellationCause` |
| `CallAbandoned` (10) | gateway | `system` | `{}`: aprobada o en curso, pero ya nadie la esperaba (AD-17, AD-18) |
| `ToolResponded` (11) | gateway | `system` | `{ isError, content }`, con `isError` normalizado (`null` → `false`) |
| `ErrorReturned` (12) | gateway | `system` | `{ code, message }`, con `code` de `ErrorCode`: lo que recibió el agente cuando la llamada no dio un resultado del servidor (FR-12). El panel muestra `message` tal cual |

### `data_protection_keys`

Claves de la cookie del panel (AD-14). Las guarda y las lee el `IXmlRepository` propio del bff, con sus consultas de `db/queries/bff/` (AD-22).

| Columna | Tipo | Nulo | Restricciones | Descripción |
| --- | --- | --- | --- | --- |
| `id` | `uuid` | No | PK | |
| `friendly_name` | `text` | No | UNIQUE | Nombre que da ASP.NET Core a la clave |
| `xml` | `text` | No | | Clave serializada |
| `created_at` | `timestamptz` | No | Por defecto `clock_timestamp()` | |

**Índices:**
- `data_protection_keys_pkey` (`id`): clave primaria
- `data_protection_keys_friendly_name_key` (`friendly_name`), único

## Enumerados

Se guardan como `smallint` y se definen en `Holdpoint.Domain` como enumerados de C# con el valor explícito de cada número. Reglas:
- Un número nunca cambia de significado ni se reutiliza: los valores nuevos se añaden al final.
- Cada columna lleva un `CHECK` con el rango válido, por ejemplo `CHECK (status BETWEEN 1 AND 5)`.
- Son la única definición de todo el sistema (AD-9): la API, SignalR, el supervisor y el `payload` de los eventos también envían el número, y el panel usa el fichero `enums.ts` generado desde `Holdpoint.Domain`.
- Además de los de las columnas, hay cuatro enumerados que solo aparecen en la API o en el `payload` de los eventos: `ClassificationSource`, `Role`, `VerdictSkipReason` y `CancellationCause`. Los de los errores, `ErrorCode` y `ConnectionFailureReason`, se declaran en [docs/api.md](api.md#códigos-de-error).

### `Classification`

Clasificación de una herramienta. Columnas: `tools.derived_classification`, `tool_settings.classification_override`, `tool_calls.classification_applied`.

| Valor | Nombre |
| --- | --- |
| 1 | `ReadOnly` |
| 2 | `Normal` |
| 3 | `Destructive` |
| 4 | `Unannotated` |

### `Policy`

Política de una herramienta. Columnas: `tool_settings.policy_override`, `tool_calls.policy_applied`.

| Valor | Nombre |
| --- | --- |
| 1 | `Allow` |
| 2 | `Block` |
| 3 | `RequireApproval` |

### `PolicySource`

Origen de la política. Columnas: `tool_calls.policy_source`.

| Valor | Nombre |
| --- | --- |
| 1 | `Proposed` |
| 2 | `Manual` |

### `SessionKind`

Tipo de sesión. Columnas: `sessions.kind`.

| Valor | Nombre |
| --- | --- |
| 1 | `Declared` |
| 2 | `Implicit` |

### `Verdict`

Veredicto del supervisor. Columnas: `tool_calls.verdict`.

| Valor | Nombre |
| --- | --- |
| 1 | `Fits` |
| 2 | `DoesNotFit` |
| 3 | `Unavailable` |

### `CallOutcome`

Cómo terminó una llamada. Columnas: `tool_calls.outcome`.

| Valor | Nombre |
| --- | --- |
| 1 | `InProgress` |
| 2 | `Forwarded` |
| 3 | `Blocked` |
| 4 | `Rejected` |
| 5 | `Expired` |
| 6 | `CancelledByAgent` |
| 7 | `ServerUnavailable` |
| 8 | `NotDelivered` |

### `HeldCallStatus`

Estado de una llamada retenida (AD-4). Columnas: `held_calls.status`.

| Valor | Nombre |
| --- | --- |
| 1 | `Pending` |
| 2 | `Approved` |
| 3 | `Rejected` |
| 4 | `Expired` |
| 5 | `CancelledByAgent` |

### `SessionEventType`

Tipo de evento del registro. Columnas: `session_events.type`.

| Valor | Nombre |
| --- | --- |
| 1 | `GoalDeclared` |
| 2 | `CallReceived` |
| 3 | `PolicyApplied` |
| 4 | `VerdictIssued` |
| 5 | `CallHeld` |
| 6 | `CallApproved` |
| 7 | `CallRejected` |
| 8 | `CallExpired` |
| 9 | `CallCancelledByAgent` |
| 10 | `CallAbandoned` |
| 11 | `ToolResponded` |
| 12 | `ErrorReturned` |

### `ClassificationSource`

Origen de la clasificación. Uso: `Tool.classificationSource` en la API.

| Valor | Nombre |
| --- | --- |
| 1 | `Derived` |
| 2 | `Manual` |

### `Role`

Rol de un usuario del panel (FR-2). Uso: `roles` en la API; los usuarios vienen de la configuración (AD-14).

| Valor | Nombre |
| --- | --- |
| 1 | `Admin` |
| 2 | `Approver` |
| 3 | `Auditor` |

### `VerdictSkipReason`

Por qué una llamada no pasó por el supervisor. Uso: `skipReason` en el `payload` de `VerdictIssued`.

| Valor | Nombre |
| --- | --- |
| 1 | `ReadOnly` |
| 2 | `Blocked` |

### `CancellationCause`

Por qué se canceló una llamada retenida. Uso: `cause` en el `payload` de `CallCancelledByAgent`.

| Valor | Nombre |
| --- | --- |
| 1 | `AgentAborted` |
| 2 | `LeaseExpired` |

## Cálculos

- **Porcentaje de llamadas retenidas** (FR-22): `count(held_calls) / count(tool_calls)` de la sesión, o 0 si no hay llamadas. `declare_goal` no cuenta, porque no genera fila en `tool_calls`.
- **Número de llamadas** de una sesión: `count(tool_calls)`.
