# Modelo de datos

Detalle del modelo de datos de Holdpoint para el MVP. Las reglas que lo gobiernan están en el [documento de arquitectura](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md), y este documento las cita por su `AD-n`. Los nombres van en inglés (AD-16), con su equivalencia en el glosario del PRD en [Glossary → Code](../_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#glossary--code).

Base de datos: PostgreSQL 18. Las convenciones valen para todas las tablas:
- Identificadores UUID v7 (`uuid`), salvo tres excepciones: `session_events.seq` (`bigint`, da el orden del registro), `settings.id` (`int`, siempre `1`, porque es una tabla de una sola fila) y `data_protection_keys`, que sigue el esquema estándar de ASP.NET Core.
- Fechas en UTC (`timestamptz`), puestas por PostgreSQL con `clock_timestamp()` (AD-18).
- Enumerados como `text`, con el nombre en PascalCase.
- El esquema, los roles y los permisos los define solo `Holdpoint.Data.Migrations` (AD-12).

Los usuarios y los agentes no están en la base de datos: vienen de la configuración (AD-14). Por eso las columnas que dicen quién hizo algo guardan su nombre como `text`.

## Diagrama

```mermaid
erDiagram
  servers ||--o{ tools : "server_id"
  tools ||--o| tool_settings : "tool_id"
  sessions ||--o{ tool_calls : "session_id"
  tools ||--o{ tool_calls : "tool_id"
  tool_calls ||--o| held_calls : "tool_call_id"
  sessions ||--o{ session_grants : "session_id"
  tools ||--o{ session_grants : "tool_id"
  sessions ||--o{ session_events : "session_id"
  tool_calls ||--o{ session_events : "tool_call_id"

  servers {
    uuid id PK
    text name UK
    text url
    bytea credential_encrypted
    timestamptz created_at
    timestamptz tools_read_at
  }
  tools {
    uuid id PK
    uuid server_id FK
    text name
    text description
    jsonb input_schema
    jsonb annotations
    text derived_classification
    bool is_active
    timestamptz discovered_at
    timestamptz retired_at
  }
  tool_settings {
    uuid tool_id PK
    text classification_override
    text policy_override
    text updated_by
    timestamptz updated_at
  }
  settings {
    int id PK
    int max_wait_minutes
    text updated_by
    timestamptz updated_at
  }
  sessions {
    uuid id PK
    text kind
    text agent_name
    text current_goal
    timestamptz started_at
    timestamptz last_activity_at
  }
  tool_calls {
    uuid id PK
    uuid session_id FK
    uuid tool_id FK
    jsonb arguments_redacted
    text goal_applied
    text classification_applied
    text policy_applied
    text policy_source
    bool session_grant_applied
    text verdict
    text verdict_explanation
    text outcome
    timestamptz received_at
    timestamptz forwarded_at
    timestamptz lease_until
    timestamptz completed_at
  }
  held_calls {
    uuid tool_call_id PK
    text status
    timestamptz held_at
    timestamptz expires_at
    timestamptz lease_until
    text decided_by
    timestamptz decided_at
    text rejection_reason
    bool session_grant
  }
  session_grants {
    uuid id PK
    uuid session_id FK
    uuid tool_id FK
    uuid held_call_id FK
    text granted_by
    timestamptz granted_at
  }
  session_events {
    bigint seq PK
    uuid id UK
    uuid session_id FK
    uuid tool_call_id FK
    text type
    text actor
    jsonb payload
    timestamptz occurred_at
  }
```

Además está la tabla `data_protection_keys`, que pertenece a la api: el esquema estándar de `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore`, para las claves de la cookie (AD-14).

## Propiedad

Cada tabla tiene un único servicio escritor (AD-3), y la migración lo impone con roles de PostgreSQL (`hp_gateway`, `hp_api`).

| Tabla | Escribe | Lee | Notas |
| --- | --- | --- | --- |
| `servers` | gateway | api, sin `credential_encrypted` | `hp_api` no tiene `SELECT` sobre esa columna (AD-10) |
| `tools` | gateway | api | Lo que declara el servidor. Se actualiza al volver a leer las herramientas |
| `tool_settings` | api | gateway | Solo hay fila si el administrador cambió algo |
| `settings` | api | gateway | Una sola fila (`id = 1`), creada por la migración con `max_wait_minutes = 5` |
| `data_protection_keys` | api | api | |
| `sessions` | gateway | api | |
| `tool_calls` | gateway | api | |
| `held_calls` | la gateway inserta; los dos cambian el estado | los dos | Excepción 1 de AD-3, solo con las transiciones de AD-4. La api escribe `decided_by`, `decided_at`, `rejection_reason` y `session_grant`; la gateway escribe `lease_until` y `decided_at` al caducar o cancelar |
| `session_grants` | api | gateway | Excepción 3 de AD-3. `INSERT … ON CONFLICT DO NOTHING` en la transacción de `Approved` |
| `session_events` | los dos, solo insertan | api | Excepción 2 de AD-3. La api inserta `CallApproved` y `CallRejected`; la gateway, el resto |

## Tablas

### `servers`

Servidor MCP registrado (FR-3). No se precarga: el de ejemplo se registra en la demo (AD-10).

| Columna | Tipo | Regla |
| --- | --- | --- |
| `name` | `text` | Único. Lo escribe el administrador |
| `url` | `text` | URL HTTP del endpoint MCP |
| `credential_encrypted` | `bytea` | AES-GCM con `HP_GATEWAY_CREDENTIAL_KEY` (AD-10). Nunca sale de la gateway |
| `tools_read_at` | `timestamptz` | Última lectura de las herramientas (FR-5) |

### `tools`

Herramienta tal como la declara el servidor (FR-4, FR-5). Restricciones de unicidad:
- (`server_id`, `name`).
- `name` entre las activas, con un índice único parcial `WHERE is_active` (AD-19).

| Columna | Tipo | Regla |
| --- | --- | --- |
| `annotations` | `jsonb` | Anotaciones tal cual llegan del servidor |
| `derived_classification` | `text` | Calculada con `Domain` (AD-9): `Unannotated` si no hay `readOnlyHint` ni `destructiveHint`; si no, `ReadOnly`, `Normal` o `Destructive` |
| `is_active` | `bool` | `false` si el servidor ya no la ofrece. Deja de ofrecerse a los agentes, pero se conserva para el registro (FR-5) |
| `retired_at` | `timestamptz` | Cuándo dejó de ofrecerse |

### `tool_settings`

Lo que el administrador cambia en una herramienta (FR-6, FR-8).

| Columna | Tipo | Regla |
| --- | --- | --- |
| `classification_override` | `text` null | Clasificación corregida. Si es `null`, vale `derived_classification` |
| `policy_override` | `text` null | Política manual: `Allow`, `Block` o `RequireApproval`. Si es `null`, se aplica la propuesta, que se calcula y no se guarda (AD-7) |

La clasificación y la política efectivas se calculan así:
- Clasificación efectiva = `classification_override ?? derived_classification`.
- Política efectiva = `policy_override ?? Domain.ProposedPolicy(clasificación efectiva)`.

El panel muestra «Manual» si `policy_override` tiene valor y «Propuesta» si no. Al cambiar la clasificación, la política solo cambia si no es manual (FR-8), sin necesidad de código adicional.

### `settings`

| Columna | Tipo | Regla |
| --- | --- | --- |
| `max_wait_minutes` | `int` | De 1 a 30, con 5 por defecto (FR-16). Se lee al retener una llamada para fijar `expires_at` (AD-5) |

### `sessions`

Sesión de un agente (AD-6).

| Columna | Tipo | Regla |
| --- | --- | --- |
| `kind` | `text` | `Declared` (la crea `declare_goal`) o `Implicit` (la sesión sin objetivo del agente, una por agente: índice único parcial sobre `agent_name WHERE kind = 'Implicit'`) |
| `agent_name` | `text` | Agente autenticado por su token (FR-10). `SessionResolver` solo acepta identificadores de sesión del mismo agente |
| `current_goal` | `text` null | Último objetivo declarado (FR-9). Siempre `null` en `Implicit` |
| `last_activity_at` | `timestamptz` | La api la usa para calcular `isActive`: hay actividad en los últimos 15 minutos o alguna llamada en curso |

### `tool_calls`

Cada llamada a una herramienta de un servidor. `declare_goal` no genera fila, solo el evento `GoalDeclared`.

| Columna | Tipo | Regla |
| --- | --- | --- |
| `arguments_redacted` | `jsonb` | Argumentos con los sensibles ya ocultos (AD-11) y sin `holdpoint_session` |
| `goal_applied` | `text` null | Objetivo con el que se evaluó la llamada (AD-7). Es el que muestran la Bandeja y la Sesión |
| `classification_applied`, `policy_applied`, `policy_source` | `text` | Lo que usó el motor en ese momento |
| `session_grant_applied` | `bool` | Si se trató como permitida por un permiso de sesión (FR-15) |
| `verdict` | `text` null | `Fits`, `DoesNotFit` o `Unavailable`. Vale `null` si no pasó por el supervisor (solo lectura o bloqueada) |
| `outcome` | `text` | `InProgress`, y al final uno de estos: `Forwarded`, `Blocked`, `Rejected`, `Expired`, `CancelledByAgent`, `ServerUnavailable` o `NotDelivered` |
| `forwarded_at` | `timestamptz` null | Reclamación antes de reenviar (AD-17): solo se reenvía si se pasa de `null` a un valor |
| `lease_until` | `timestamptz` null | Arrendamiento mientras la llamada está en curso (AD-18) |
| `completed_at` | `timestamptz` null | Cuándo terminó: el agente recibió la respuesta o el error, o la llamada se abandonó |

### `held_calls`

Llamada retenida (FR-13 a FR-17). La clave es `tool_call_id`.

| Columna | Tipo | Regla |
| --- | --- | --- |
| `status` | `text` | `Pending`, `Approved`, `Rejected`, `Expired` o `CancelledByAgent`. Solo cambia de `Pending` a un estado final, con las condiciones de AD-4 |
| `expires_at` | `timestamptz` | `held_at + max_wait_minutes`, fijado al retener la llamada |
| `lease_until` | `timestamptz` | Lo renueva el esperador en cada tick (+30 s). Si vence, la llamada pasa a `CancelledByAgent` (AD-18) |
| `decided_by` | `text` null | Responsable que aprobó o rechazó |
| `rejection_reason` | `text` null | Motivo opcional (FR-14) |
| `session_grant` | `bool` | Si la aprobación concedió permiso de sesión |

Índice: (`status`, `expires_at`), para la Bandeja y el barrido.

### `session_grants`

Permiso de sesión (FR-15). Único: (`session_id`, `tool_id`). Lo crea la primera aprobación que lo concede.

### `session_events`

Registro de eventos de solo inserción (AD-13). Se ordena por `seq` (`bigint generated always as identity`). Índice: (`session_id`, `seq`).

| `type` | Escribe | `payload` |
| --- | --- | --- |
| `GoalDeclared` | gateway | `{ goal, previousGoal }` |
| `CallReceived` | gateway | `{ tool, server, arguments }`, con los argumentos ocultos |
| `PolicyApplied` | gateway | `{ classification, policy, policySource, sessionGrantApplied }` |
| `VerdictIssued` | gateway | `{ verdict, explanation }`, o `{ verdict: null, skipReason: readOnly \| blocked }` |
| `CallHeld` | gateway | `{ expiresAt }` |
| `CallApproved` | api | `{ sessionGrant }` |
| `CallRejected` | api | `{ reason }` |
| `CallExpired` | gateway | `{}` |
| `CallCancelledByAgent` | gateway | `{ cause: agentAborted \| leaseExpired }` |
| `CallAbandoned` | gateway | `{}`: aprobada o en curso, pero ya nadie la esperaba (AD-17, AD-18) |
| `ToolResponded` | gateway | `{ isError, content }`, con `isError` normalizado (`null` → `false`) |
| `ErrorReturned` | gateway | `{ code, message }`: lo que recibió el agente cuando la llamada no llegó al servidor (FR-12) |

`actor` es el nombre del agente o del responsable, o `system`, según quién provocó el hecho.

## Cálculos

- **Porcentaje de aprobación humana** (FR-22): `count(held_calls) / count(tool_calls)` de la sesión, o 0 si no hay llamadas. `declare_goal` no cuenta, porque no genera fila en `tool_calls`.
- **Número de llamadas** de una sesión: `count(tool_calls)`.
