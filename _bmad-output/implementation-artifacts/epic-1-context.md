# Epic 1 Context: Registrar un servidor

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

El administrador pone un servidor MCP detrás de la pasarela y ve sus herramientas con su clasificación y su política efectiva. Con esta épica nace `Holdpoint.Gateway`, que es la única que conoce la credencial de cada servidor. Hace el alta de forma atómica a petición del bff y guarda lo que declara el servidor, ya clasificado con `Domain`. Es la segunda mitad del corte de la entrega 2, junto con la épica 0. La épica 3 decide luego cada llamada con estas herramientas y con su política propuesta. Objetivo de calendario: la 1.1 y la 1.2 el fin de semana del 26 y 27 de diciembre, y el cierre de la épica (con la 1.3 si da tiempo), la revisión y la pull request el del 2 y 3 de enero.

## Stories

- Story 1.1: Registrar un servidor
- Story 1.2: Ver las herramientas de un servidor
- Story 1.3: Volver a leer las herramientas (al final de la cola; recortable a líneas futuras si no da tiempo)

## Requirements & Constraints

- **Alta atómica.** El alta pide nombre (100 caracteres como máximo), URL (2048) y, si el servidor la pide, credencial (4096). Si la conexión, la negociación de versión (`server/discover` o `initialize`) o `tools/list` fallan, no se guarda nada en `servers` ni en `tools`. Un servidor que habla MCP sin una versión común da `reason` 8 (`unsupported_version`), distinto de uno que no habla MCP (`not_an_mcp_server`, `reason` 6). Los fallos de conexión dan `422` con `code` y, salvo el rechazo de la credencial, con `reason` (`ConnectionFailureReason`). Si el servidor responde `401` o `403`, es `server_credential_rejected`, sin `reason`. El resto de errores: `409 tool_conflict`, `409 server_name_taken`, `400 invalid_request` y `503 gateway_unavailable`.
- **Credencial.** Nunca sale de la gateway: ni en una respuesta del bff, ni en los logs, ni en un evento. Es opcional: sin ella no hay cabecera `Authorization` y `hasCredential` es `false`. El panel solo muestra «Credencial guardada» o «Sin credencial», según `hasCredential`.
- **Nombres de herramienta.** Son únicos entre los servidores activos. `declare_goal` (herramienta) y `holdpoint_session` (argumento) están reservados. Un conflicto deja todo sin cambios.
- **Nombre del servidor.** Es único sin distinguir mayúsculas ni acentos.
- **Clasificación** a partir de las anotaciones, en este orden: sin `readOnlyHint` ni `destructiveHint` → `Unannotated`; `readOnlyHint: true` → `ReadOnly`; `destructiveHint: false` explícito → `Normal`; el resto → `Destructive`.
- **Política propuesta:** `ReadOnly` → permitir; `Destructive` → pedir aprobación; `Normal` → permitir; `Unannotated` → pedir aprobación. Se calcula y no se guarda. `Domain.ProposedPolicy` se adelantó a la 1.1 (spec 1.1.2, decisión de Francisco del 2026-12-25), para que `201 Server` devuelva cada herramienta completa; el AC-1 de la 1.2 ya está cubierto.
- **Política efectiva** = manual ?? propuesta, con su origen (`Proposed` o `Manual`). La clasificación efectiva sigue la misma regla, pero la corrección manual (FR-8) está recortada: `classification_override` existe y queda sin uso.
- **Relectura (1.3).** Las herramientas nuevas entran sin ajustes. Las ausentes se retiran (`is_active = false`, `retired_at`) y se conservan. Las que reaparecen vuelven con sus ajustes. Las que cambian de anotaciones se reclasifican, respetando `tool_settings`. `tools_read_at` se actualiza en la misma transacción. Si falla, no cambia nada.
- **Roles.** Todo `/api/servers*` y las pantallas de Servidores exigen el rol de administrador. Sin él, la API responde `403` y Servidores no aparece en la navegación.
- **Aislamiento.** `/internal/*` de la gateway no responde desde fuera, y sin `X-Holdpoint-Service-Key` responde `401`.
- **Idioma** (norma de Francisco del 2026-12-25). Las salidas del sistema van en inglés: logs, títulos y `detail` de `ProblemDetails`, mensajes de excepción y textos del OpenAPI. Estos últimos salen de `[EndpointSummary]`, `[EndpointDescription]` y `[Description]`, no de los comentarios XML. Los comentarios y la documentación van en castellano. Los textos de la interfaz, en el idioma seleccionado (`t()`). Los textos que recibe el agente por MCP también irán en inglés (en `Domain`), con su cambio en el PRD y en `docs/api.md` cuando toque.
- **Pruebas.** TDD con subagente aislado, una prueba por criterio. Los criterios de compose van como humo en `tests/smoke/`. La integración (repositorios de la gateway y del bff) lleva `Category=Integration` y usa Testcontainers en Linux; en Windows, CI la excluye por su trait.

## Technical Decisions

- **Flujo del alta (AD-10).** Panel → `POST /api/servers` (bff) → `POST /internal/servers` (gateway, `:8090`, `X-Holdpoint-Service-Key`) → servidor MCP con `Authorization: Bearer <credencial>`, si la hay. La gateway responde `201 { id }`.
- **Plazos.** De la gateway al servidor, 10 s (`HP_GATEWAY_CONNECT_TIMEOUT_SECONDS`), que incluyen la conexión, `initialize` y `tools/list`. El bff espera a la gateway 30 s (`HP_BFF_GATEWAY_TIMEOUT_SECONDS`, `HP_GATEWAY_INTERNAL_URL`), y solo da `503 gateway_unavailable` si no llega a ella o si la gateway no responde en ese plazo.
- **Cifrado.** AES-GCM con un nonce aleatorio de 12 bytes delante del texto cifrado y su etiqueta. La clave de 32 bytes es el SHA-256 de `HP_GATEWAY_CREDENTIAL_KEY`, que solo tiene la gateway. Se guarda en `servers.credential_encrypted`.
- **Escritor único (AD-3).** La gateway escribe `servers` y `tools`. El bff los lee, pero sin `SELECT` sobre `credential_encrypted`. `tool_settings` la escribe el bff: la crea la 1.2 (vacía) y la escriben las historias de la épica 2.
- **Esquema.** Cada historia añade una migración nueva solo con sus tablas y sus `GRANT`.
  - `servers`: `name` con la intercalación ICU no determinista `ci_ai`, que crea la migración, `url`, `credential_encrypted`, `created_at` y `tools_read_at`.
  - `tools`: `servers_id`, `name` (exacto), `description`, `input_schema` y `annotations` en `jsonb`, `derived_classification` (`smallint`), `is_active`, `discovered_at` y `retired_at`. Tiene un `UNIQUE (servers_id, name)`, un `UNIQUE (name) WHERE is_active` y un `CHECK` que obliga a `is_active` y `retired_at IS NULL` a coincidir.
  - Identificadores UUID v7 y claves foráneas `<tabla>_id`.
- **SQL (AD-22).** Solo en `db/queries/gateway/` y `db/queries/bff/`, un fichero `<tabla>_<operación>.sql` por consulta, con un comentario en español y parámetros con nombre. Se ejecutan con Dapper y un `SqlCatalog` incrustado. Una prueba de cada servicio comprueba que no hay SQL en el código y que el catálogo coincide con su carpeta.
- **Gateway nueva.** `Holdpoint.Gateway` va en `Core/` (el motor de decisión, que llega con la épica 3) y `Adapters/`, con su proyecto `Holdpoint.Gateway.Tests`. Se publica `:8080` (solo `/mcp`), y el humo `epic-0-AC1` exige ligarlo a `127.0.0.1`. `:8090` es solo de la red `internal`. Comparte con `sample-server` la red `servers`. En el compose, depende de `migrations` con `service_completed_successfully`. Recibe `HP_GATEWAY_DB_PASSWORD`, `HP_SERVICE_KEY` y `HP_GATEWAY_CREDENTIAL_KEY`, y no monta carpetas del proyecto.
- **Logs.** Serilog en JSON, a la salida estándar y a ficheros diarios en el volumen `logs`. Nunca cuerpos de petición ni credenciales.
- **bff (AD-21).** `ServersController` con `[Authorize(Roles = Admin)]`, `ServerDto` en `Presentation/` y `ServerTransformer` puro. Los servicios llaman a la gateway, y `Data/` lee con Dapper. Los errores son `ProblemDetails`, con `code`/`codeDesc` y `reason`/`reasonDesc` (enumerados `ErrorCode` y `ConnectionFailureReason` de `Domain`). En las pruebas del bff en memoria, la gateway se sustituye por un doble.
- **Contrato (AD-20).** El `docs/openapi.yaml` generado debe coincidir con `docs/openapi-objetivo.yaml` en `POST /api/servers`; cada diferencia se resuelve a conciencia.
- **Panel (AD-23).** Las páginas `Servers`, `ServerNew` y `Server` van con TanStack Query. Componentes: `ServerForm` (1.1), y `ToolTable` y `PolicyMark` (1.2). Los primitivos nuevos se añaden con su primer uso, todo con `tokens.css`, CSS Modules, Vitest y una historia de Storybook por componente con sus variantes principales.

## UX & Interaction Patterns

- **Servidores (`/servers`).** Nombre, URL, número de herramientas activas y «Última lectura» (`toolsReadAt`), con «Registrar servidor». Sin servidores: «Todavía no hay servidores. Registra el primero.».
- **Alta de servidor (`/servers/new`).** En un diálogo sobre la lista. La credencial, opcional, va en un campo de contraseña. «Registrar» se activa con nombre y URL y muestra «Conectando…» mientras espera. Si va bien, lleva a `/servers/{id}`. Si falla, muestra el motivo, conserva el nombre y la URL y vacía la credencial. «Cancelar» cierra el diálogo. `server_name_taken` se muestra junto al nombre: «Ya hay un servidor con ese nombre.».
- **Mensajes de error.** Se traducen por `ErrorCode`, y `{motivo}`, por `ConnectionFailureReason`. Por ejemplo, «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.», «El servidor no aceptó la credencial. No se ha guardado nada.», o «El servidor pide una credencial. No se ha guardado nada.» si no se envió, y «No se pudo llegar a la pasarela. No se ha guardado nada.». En la relectura terminan en «No se ha cambiado nada.».
- **Servidor (`/servers/{id}`).** Herramientas con descripción, clasificación, política y la marca «Propuesta» o «Manual», más «Credencial guardada» o «Sin credencial». Si el servidor no existe: «No existe este servidor», con enlace a la lista. La relectura resume «{n} nuevas, {n} retiradas, {n} cambiadas» con solo las partes que no son cero, o «Sin cambios».
- **Comunes.** Estados vacío, cargando (con esqueletos) y error con «Reintentar». Un único `h1` por pantalla y el título «{Pantalla} · Holdpoint».

## Cross-Story Dependencies

- La épica se apoya en la 0: `sample-server` (0.4), y el acceso y la navegación por rol (0.5 y 0.6).
- La 1.1 crea la gateway, `servers`, `tools`, la clasificación en `Domain` y el alta de extremo a extremo.
- La 1.2 depende de la 1.1: añade `tool_settings`, `GET /api/servers/{id}` y la política efectiva con ajustes. `Domain.ProposedPolicy` ya existe desde la 1.1.
- La 1.3 depende de la 1.1 y la 1.2, porque respeta `tool_settings`.
- La épica 3 usa las herramientas registradas y la política propuesta, y la 2 escribe `tool_settings`.
