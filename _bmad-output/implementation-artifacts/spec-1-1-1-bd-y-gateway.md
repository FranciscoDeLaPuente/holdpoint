---
title: 'Historia 1.1 (1 de 3): tablas y alta en la gateway'
type: 'feature'
created: '2026-12-25'
status: 'done'
baseline_commit: '0c742ff01326a88f278855cdc8c2dbd4a0a8e4b0'
route: 'dispatch'
review_loop_iteration: 1
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-1-context.md'
  - '{project-root}/docs/api.md'
  - '{project-root}/docs/modelo-datos.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** No hay dónde registrar un servidor MCP. Faltan las tablas `servers` y `tools` y la gateway que conecta con el servidor, lee sus herramientas y guarda la credencial cifrada (FR-3, FR-4, AD-10).

**Approach:** Una migración nueva con `ci_ai`, `servers`, `tools` y sus `GRANT`. La clasificación va en `Domain`. Se crea `Holdpoint.Gateway` con `POST /internal/servers` en `:8090` (clave de servicio, alta atómica y errores `ProblemDetails`) y `:8080` publicado solo en `127.0.0.1`. Llevan Serilog y el servicio `gateway` en el compose. Es la primera de las tres specs de la historia 1.1 (Issue #3, tickets #4 y #5). El bff (#83) y el panel (#6) van en las siguientes.

## Boundaries & Constraints

**Always:**
- Versiones del Stack: `ModelContextProtocol.AspNetCore` 2.4.0 (cliente MCP incluido), Npgsql 10.0.3, Dapper 2.1.100, Serilog.AspNetCore 10.0.0, Serilog.Sinks.File 7.0.0, Mvc.Testing 10.0.15, Testcontainers.PostgreSql 4.17.0 y xunit.v3 4.0.3.
- Gateway en `Core/` y `Adapters/` (cliente MCP, repositorio, cifrado), con `public partial class Program`.
- Errores como en el bff: `ProblemDetails` con `code`/`codeDesc` (snake_case del miembro) y, en los fallos de conexión salvo la credencial, `reason`/`reasonDesc`.
- Plazo total de 10 s (`HP_GATEWAY_CONNECT_TIMEOUT_SECONDS`) para la conexión, `initialize` y `tools/list`.
- Credencial con AES-GCM: nonce de 12 bytes delante del texto cifrado y su etiqueta, y clave = SHA-256 de `HP_GATEWAY_CREDENTIAL_KEY`.
- La clave de servicio (`HP_SERVICE_KEY`) se compara en tiempo constante. Sin `HP_SERVICE_KEY` o sin `HP_GATEWAY_CREDENTIAL_KEY`, la gateway no arranca.
- El SQL, solo en `db/queries/gateway/`, con `SqlCatalog` incrustado y el rol `hp_gateway` (AD-22).
- El alta, en una transacción: si algo falla, no queda ninguna fila.
- Identificadores `Guid.CreateVersion7()`. Código en inglés y comentarios en español.

**Never:**
- Nada del bff, del panel ni de nginx.
- Ni `/mcp` ni el motor de decisión (épica 3): en esta spec, `:8080` solo escucha.
- Ni la relectura (1.3), ni `tool_settings` (1.2), ni `UPDATE` sobre `servers` o `tools`.
- Ninguna credencial ni contraseña escrita fuera de `.env.example`: las pruebas las generan.
- Ni cuerpos de petición ni credenciales en los logs.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Cuerpo inválido | Falta `name`, `url` o `credential`, o pasan de 100, 2048 o 4096 caracteres, o la URL no es `http(s)` absoluta | `400` `code` 19 | No conecta con el servidor |
| Nombre repetido | Ya existe uno igual sin distinguir mayúsculas ni acentos | `409` `code` 4, sin conectar con el servidor | El índice `servers_name_key` lo garantiza también en carrera |
| No resuelve / rechaza / TLS / no 2xx | DNS que falla, puerto cerrado, certificado inválido, HTTP 5xx o 404 | `422` `code` 2 con `reason` 3, 2, 4 o 5 | Nada guardado |
| Plazo agotado | El servidor no completa en 10 s | `422` `code` 2, `reason` 1 | Nada guardado |
| Nombre repetido dentro del servidor | `tools/list` trae dos veces el mismo nombre | `409` `code` 5 | Nada guardado |
| Ruta interna por `:8080` | `POST /internal/servers` en el puerto publicado | `404` | — |
| Sin versión de MCP común | El servidor habla MCP, pero ninguna versión que soporte coincide con las del cliente (responde `-32022` o una `protocolVersion` desconocida) | `422` `code` 2 con `reason` 8 (`unsupported_version`) | Nada guardado |

**Decisiones (Francisco):**
- 2026-12-25: la historia 1.1 se parte en tres specs (BD y gateway, bff y panel), en la misma rama `task/3-registrar-un-servidor`. Esta es la primera.
- 2026-12-25: la sonda no fija la versión de MCP: deja que el cliente negocie (`server/discover` y, si el servidor no lo entiende, `initialize` con la versión común). Un servidor que habla MCP sin una versión común no es un «no MCP»: se distingue con el motivo nuevo `ConnectionFailureReason.UnsupportedVersion = 8` (`unsupported_version`), con `code` 2. Entra en `Domain`, `docs/api.md`, `docs/openapi-objetivo.yaml` y la tabla de `{motivo}` de EXPERIENCE.md («no hay una versión de MCP común»); el texto del panel llega con la spec 1.1.3.

</frozen-after-approval>

## Code Map

- `db/migrations/V001__roles.sql`, `V002__data_protection_keys.sql`, `src/Holdpoint.Data.Migrations/Migrator.cs`: la nueva migración es `V003__servers_and_tools.sql`, con el esquema de `docs/modelo-datos.md` (`servers` y `tools`, con los índices y el `CHECK` nombrados). `hp_gateway`: `SELECT, INSERT`. `hp_bff`: `SELECT (id, name, url, created_at, tools_read_at)` en `servers` y `SELECT` en `tools`.
- `src/Holdpoint.Bff/Data/SqlCatalog.cs`, `Presentation/ProblemFactory.cs`, `Program.cs` (Serilog, `NpgsqlDataSource`), `Dockerfile` y `Holdpoint.Bff.csproj` (recursos `.sql`): patrones que se copian en la gateway, sin compartir código con el bff.
- `src/Holdpoint.Domain/Enums/Classification.cs`, `ErrorCode.cs`, `ConnectionFailureReason.cs`: ya existen y no cambian.
- `src/Holdpoint.SampleServer/`: cinco herramientas, `401` sin Bearer válido y `/mcp` sin estado. Sirve de modelo para los servidores falsos de las pruebas.
- `tests/Holdpoint.Bff.Tests/SqlCatalogTests.cs`, `LoggingTests.cs`, `DataProtectionPersistenceTests.cs`, `tests/Holdpoint.Data.Migrations.Tests/DataProtectionKeysMatrixTests.cs`: patrones de la prueba de catálogo, de logs y de Testcontainers con `Migrator.Run`.
- `docker-compose.yml`, `.env.example` (ya trae las variables `HP_*` de la gateway), `tests/smoke/lib/comun.sh`, `0-5-AC13_bff_espera_a_migrations.sh`, `0-4-AC5_sample_server_aislado.sh` (sondas con `curlimages/curl` por red) y `epic-0-AC1_puertos_solo_en_localhost.sh` (exige `127.0.0.1`).
- `.github/workflows/ci.yml`: ya excluye `Category=Integration` en Windows. Basta con añadir los proyectos a `Holdpoint.sln`.

## Tasks & Acceptance

**Execution:**
- [x] `db/migrations/V003__servers_and_tools.sql`: crea `ci_ai`, las tablas, los índices y los `GRANT`.
- [x] `src/Holdpoint.Domain/Enums/ConnectionFailureReason.cs`, `docs/api.md`, `docs/openapi-objetivo.yaml`, `src/panel/src/domain/enums.ts` (regenerado con `HP_UPDATE_ENUMS=1`), la tabla de `{motivo}` de `_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md` y `src/Holdpoint.Gateway/Adapters/McpProbe.cs`: el motivo 8 y la negociación de versión sin fijarla.
- [x] `src/Holdpoint.Domain/ToolClassifier.cs`: `Classify(bool? readOnlyHint, bool? destructiveHint)` y la constante del nombre reservado `declare_goal`.
- [x] `db/queries/gateway/*.sql`: comprobar el nombre del servidor y las herramientas activas, e insertar el servidor y las herramientas.
- [x] `src/Holdpoint.Gateway/`: `Program.cs` (Kestrel en `:8080` y `:8090`, `/internal/*` solo en `:8090`, filtro de la clave de servicio y Serilog en `gateway-.json`), `Adapters/` (sonda MCP con Bearer y la traducción de fallos a `reason`, repositorio Dapper, `SqlCatalog`, cifrado), `Core/` (orquestación del alta), `Dockerfile` y `.csproj`.
- [x] `tests/Holdpoint.Gateway.Tests/`: gateway en memoria con servidores MCP falsos en Kestrel `127.0.0.1:0`, PostgreSQL de Testcontainers (`Category=Integration` en los repositorios) y las filas de la matriz.
- [x] `tests/Holdpoint.Domain.Tests/`: AC-19 a AC-22.
- [x] `docker-compose.yml`: servicio `gateway` (redes `internal` y `servers`, `127.0.0.1:8080:8080`, volumen `logs`, espera a `migrations`).
- [x] `tests/smoke/1-1-AC1_alta_del_servidor_de_ejemplo.sh`, `1-1-AC12_rutas_internas_aisladas.sh` y `1-1-AC17_gateway_espera_a_migrations.sh`.
- [x] `Holdpoint.sln`: añadir los proyectos.

**Acceptance Criteria:** conservan el número de la historia 1.1 y cubren solo la parte de la gateway y la base de datos.
- AC-1. Given `sample-server` en el compose, when se hace `POST /internal/servers` con la clave de servicio, «Gestor de tareas», `http://sample-server:8080/mcp` y su token, then responde `201 { id }` y quedan una fila en `servers` con `tools_read_at` y cinco en `tools`, activas y con su clasificación.
- AC-2. Given una URL que no responde en 10 s, rechaza la conexión o no resuelve, when se registra, then responde `422` `code` 2 con `reason` 1, 2 o 3, y `servers` y `tools` siguen vacías.
- AC-3. Given un servidor que responde `401` o `403`, when se registra, then responde `422` `code` 22 sin `reason` y no guarda nada.
- AC-4. Given un servidor que responde `200` pero no habla MCP, when se registra, then responde `422` `code` 3 con `reason` 6 y no guarda nada.
- AC-5. Given otro servidor activo con `list_tasks`, o un servidor con una herramienta `declare_goal`, when se registra, then responde `409` `code` 5 y no guarda nada.
- AC-6. Given «Gestor de tareas» registrado, when se registra «gestor de TAREAS» o «Géstor de tareas», then responde `409` `code` 4.
- AC-7. Given un alta correcta, when se lee `servers`, then `credential_encrypted` se descifra con AES-GCM a la credencial original y no la contiene en claro, `hp_bff` recibe `permission denied` al leer esa columna, y ni la respuesta ni los logs de la gateway contienen la credencial.
- AC-8. Given un alta, when la gateway conecta con el servidor, then este recibe `Authorization: Bearer <credencial>` en todas sus peticiones (`server/discover` o `initialize`, y `tools/list`), y un servidor que solo habla una versión anterior (por ejemplo, `2024-11-05` con `initialize`) se registra igual.
- AC-12. Given la gateway en el compose, when se sondea `:8090` desde el host, `/internal/servers` por `:8080` y `:8090` desde la red `internal` sin clave o con una errónea, then no responde, responde `404` y responde `401`, respectivamente.
- AC-15. Given la gateway, when una prueba compara su `SqlCatalog` con `db/queries/gateway/` y busca nombres en su código, then cada fichero se usa y cada nombre usado existe.
- AC-16. Given la gateway en marcha, when atiende un alta, then escribe JSON de Serilog a la salida estándar y en un fichero diario de `HP_LOG_DIRECTORY` con 30 días de retención, sin cuerpo de petición ni credencial.
- AC-17. Given `docker compose config`, when el humo lo recorre, then `gateway` está en `internal` y `servers`, monta `logs`, publica solo `127.0.0.1:8080`, no monta carpetas y espera a `migrations` con `service_completed_successfully`. Con `docker compose up`, sigue en marcha.
- AC-18. Given las pruebas de los repositorios de la gateway, when se ejecutan, then llevan `Category=Integration` y usan PostgreSQL 18 de Testcontainers.
- AC-19 a AC-22. Given las anotaciones de la historia, when `ToolClassifier.Classify` las evalúa, then devuelve `Unannotated`, `ReadOnly`, `Normal` o `Destructive` como dicen AC-19 a AC-22 de la historia 1.1.

## Design Notes

- El nombre repetido se comprueba antes de conectar, para no hacer esperar 10 s por un error que ya se conoce. El índice cubre las carreras: si la inserción viola `servers_name_key`, responde 4; si viola `tools_name_active_key`, 5.
- Traducción de fallos: 401 y 403 dan 22; otra respuesta no 2xx, `reason` 5; `initialize` o un JSON-RPC inválido, `code` 3 con `reason` 6; cualquier otro fallo, `reason` 7, con el detalle solo en el log.
- `holdpoint_session` como argumento reservado no se comprueba aquí: ningún criterio de la 1.1 lo pide, y llega con la épica 3.
- «Desde fuera» en AC-12 quiere decir el anfitrión. La red `servers` alcanza `:8090`, pero sin la clave recibe `401`.

## Implementation Notes

- ~~El cliente MCP 2.4.0 prueba antes `server/discover`. `McpProbe` fija `ProtocolVersion = "2025-11-25"` para usar `initialize` (AC-8).~~ Sustituido por la decisión del 2026-12-25: fijarla convertía en mínima esa versión y rechazaba como `not_an_mcp_server` los servidores de versiones anteriores y los de `2026-07-28`.
- La guarda «`/internal` por `:8080` da 404» mira `Connection.LocalPort`. `TestServer` no tiene puerto, así que solo la cubre el humo de AC-12.
- Los `422` llevan un `detail` genérico, sin URL ni credencial. Los fallos con `reason` 7 van al log con la excepción completa.
- Las pruebas de la matriz (`RegistrationMatrixTests.cs`) las escribió el autor de pruebas con la implementación ya hecha, a partir de la auditoría de la matriz, así que no pasaron por rojo.
- Revisión: las pruebas de los hallazgos corregidos (`RegistrationReviewTests.cs`, `SchemaReviewTests.cs`) las escribió el autor de pruebas en rojo antes de corregir. El bucle de reintento del humo AC-1, que estaba congelado, se cambió con el visto bueno de Francisco (2026-12-25). Al final, 96 de 96 pruebas y los humos de la gateway en verde.
- Iteración 1 (versión de MCP): la sonda negocia sin fijar la versión. El SDK 2.4.0 siempre acaba en `initialize`, aunque `server/discover` responda `-32022`, y la falta de versión común llega como una `McpException` local que empieza por «Server protocol version mismatch». Solo esa excepción y las dos con tipo (`UnsupportedProtocolVersionException` y `-32022`) dan el motivo 8; los errores remotos siguen siendo `code` 3, `reason` 6. Los servidores falsos de `VersionNegotiationTests` y de `RegistrationMatrixTests` se corrigieron para cumplir la especificación de MCP, con el visto bueno de Francisco, y se quitaron un reintento y una detección por mensaje que solo existían para ellos.
- Norma nueva de Francisco (2026-12-25): todo lo público, documentado con comentarios XML en español, y comentarios del porqué en lo difícil. La gateway, `ToolClassifier` y `ConnectionFailureReason` quedan sin ningún CS1591. El resto del código y la comprobación automática van en la rama `chore/documenta-codigo-publico`.

## Spec Change Log

- **2026-12-25, iteración 1.** Hallazgo de Francisco tras cerrar la spec: no se distinguía un servidor que no es MCP de uno de otra versión, porque `McpProbe` fijaba `ProtocolVersion = "2025-11-25"`, y en el SDK 2.4.0 la versión fijada es también la mínima. Cambios: AC-8 pide el Bearer en todas las peticiones, no en `initialize`, y un servidor antiguo debe registrarse. Hay una fila nueva en la matriz para «sin versión común», con `reason` 8, y una tarea para el enumerado y los documentos. Estado que se evita: rechazar servidores MCP válidos de otras versiones. KEEP: todo lo demás de la gateway, de la migración y de las correcciones de la revisión no cambia y sus pruebas siguen congeladas; solo cambian la sonda, la prueba de AC-8 (con el visto bueno de Francisco) y lo nuevo del motivo 8.

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | ciega | Faltan en el diff las pruebas de la matriz | false | — | El fichero existe, sin seguimiento todavía, y sus 14 pruebas pasan en la suite (85 de 85). El diff se generó antes de crearlo |
| 2 | ciega, casos límite, verificación | Un `Content-Type` que no es JSON da 500 en vez de 400 | medium | patch | `ReadFromJsonAsync` lanza `InvalidOperationException` y `Program.cs` solo captura `JsonException` |
| 3 | ciega | `tools.is_active` sin `DEFAULT true` | low | patch | Lo pide `docs/modelo-datos.md`; ahora solo funciona porque `tools_insert.sql` escribe `true` |
| 4 | ciega | Sin `CHECK` de longitud de `name` y `url` en la base de datos | low | patch | El modelo de datos los marca como restricciones; la corrección es directa |
| 5 | ciega, casos límite | No se recortan los espacios del nombre ni de la URL, y se acepta una credencial solo con espacios | medium | patch | « Gestor de tareas» se salta AC-6 con `ci_ai` |
| 6 | ciega, casos límite | Una credencial en la URL (`user:pass@`) queda en claro y legible por `hp_bff` | medium | patch | `Uri.TryCreate` acepta la parte de usuario; incumple AD-10 |
| 7 | ciega, casos límite | El bucle de reintento del humo AC-1 nunca reintenta | medium | patch (autor de pruebas) | `-w '\n%{http_code}'` imprime `000` aunque no conecte, así que `respuesta` nunca está vacía |
| 8 | ciega | AC-6 no comprueba que no se conecta con el servidor | low | patch (autor de pruebas) | La fila de la matriz lo pide; `FakeMcpServer` ya registra las peticiones |
| 9 | ciega, casos límite | `HttpClientTransport` sin `await using` | low | patch | Si `CreateAsync` falla, nadie libera el transporte; la corrección es una línea |
| 10 | ciega, casos límite | El log de fallos no clasificados puede contener la credencial | medium | patch | Una credencial con CR/LF o caracteres no ASCII hace fallar la cabecera, y el mensaje de la `FormatException` puede citar el valor. Se agrupa con el 15 |
| 11 | ciega | El texto cifrado no va ligado a su fila (sin AAD) | low | rechazado | Hace falta escribir en la base para aprovecharlo, y la corrección añade un parámetro que también tendría que usar el descifrado futuro |
| 12 | ciega | La gateway no tiene `healthcheck` | low | rechazado | Ningún servicio depende hoy de su salud; el bff da 503 si no llega a ella |
| 13 | ciega, casos límite | Un plazo inválido o enorme pasa al valor por defecto o lanza una excepción | low | rechazado | Es poco probable y obliga a añadir validación de arranque |
| 14 | ciega | Las pruebas no restauran las variables de entorno ni borran sus carpetas temporales | low | rechazado | No se demuestra ningún daño; el aislamiento por ensamblado es intencionado |
| 15 | casos límite | Una credencial con caracteres de control o no ASCII da un error equivocado | medium | patch | Va con el 10: validar ASCII imprimible (0x21-0x7E) y responder 400 `code` 19 |
| 16 | casos límite | El sistema operativo puede dar `SocketError.TimedOut` | false | — | El plazo de 10 s cancela antes que el del sistema operativo (unos 2 min) |
| 17 | casos límite | Una cancelación por plazo envuelta en `IOException` sale como `Other` o `Protocol` | low | patch | Basta con mirar `deadline.IsCancellationRequested` antes de traducir el error |
| 18 | casos límite | Error de PostgreSQL: 500 sin `ProblemDetails` | low | rechazado | El bff (spec 1.1.2) trata los 5xx; no hay diferencia visible para la persona |
| 19 | casos límite | Otra violación de unicidad sale como `tool_conflict` | false | — | Las de `pkey` con UUID v7 no ocurren, y la de `tools_servers_id_name_key` la evita la comprobación de duplicados |
| 20 | casos límite | `Declare_Goal` con otras mayúsculas pasa | false | — | Los nombres MCP son identificadores exactos (`tools.name` es exacta) |
| 21 | casos límite | Un servidor sin herramientas se guarda | false | — | MCP lo permite y la relectura (1.3) puede traerlas después |
| 22 | casos límite | Un token con comillas rompe el JSON del humo | false | — | El token de `.env.example` no tiene comillas, y el humo usa ese |
| 23 | casos límite | La reutilización del puerto en `ClosedPortUrl` da una prueba intermitente | low | rechazado | Es muy poco probable, y la solución complica el soporte |
| 24 | verificación | Las ramas de carrera (`23505`) no tienen prueba | medium | patch (autor de pruebas) | Las comprobaciones previas siempre ganan cuando las peticiones van en serie |
| 25 | verificación | Nadie comprueba el contenido guardado (`description`, `input_schema`, `annotations`) | medium | patch (autor de pruebas) | Es el contrato de datos de la 1.2 |
| 26 | secretos | Sin hallazgos | — | — | — |
| 27 | ciega, casos límite, verificación (iteración 1) | La regla «protocol version» en cualquier `McpException` atrapa errores remotos y otros mensajes del SDK, que salen como `reason` 8 en vez de 6 | medium | patch | Comprobado con el SDK 2.4.0: el error remoto `-32602` «Unsupported protocol version» y «Header mismatch: … protocol version» entran por esa rama. La corrección es reconocer solo la excepción local del SDK, que empieza por «Server protocol version mismatch» y no es `McpProtocolException` |
| 28 | ciega, casos límite, verificación (iteración 1) | La única prueba del motivo 8 pasa por la rama del mensaje; las ramas con tipo (`-32022`) no las ejecuta nada, y nada prueba un JSON-RPC que no es MCP | medium | patch (autor de pruebas) | Experimento: con `-32022` en `server/discover`, el SDK pasa a `initialize` y falla allí por el mensaje |
| 29 | ciega (iteración 1) | `code` 2 hace que el panel diga «No se pudo conectar…» aunque sí conectó | low | rechazado | El texto del motivo 8 llega con la spec 1.1.3, que puede redactarlo; el `code` lo fijó la decisión del 2026-12-25 |
| 30 | ciega (iteración 1) | El `detail` del motivo 8 no dice qué versiones había | low | patch | El mensaje local del SDK ya trae «Expected …, got …», sin datos sensibles; basta con incluirlo |
| 31 | ciega, casos límite (iteración 1) | La prueba de AC-8 no comprueba el orden `server/discover` → `initialize` ni que se registrara el apretón con el servidor actual | low | rechazado | El orden lo decide el SDK, no la gateway; cambiarla exige tocar otra vez una prueba congelada |
| 32 | ciega, casos límite (iteración 1) | `RawMcpServer` está en otro fichero de pruebas, da 500 con un GET o un DELETE y no valida el token | low | rechazado | Las pruebas que lo usan pasan y no dependen de eso; es estilo del soporte de pruebas |
| 33 | ciega (iteración 1) | `_ => null!` en el servidor escrito a mano de la matriz | low | rechazado | Estético |
| 34 | ciega (iteración 1) | `Matriz_UnsupportedVersion_vale_8` repite lo que comprueba `DomainEnumsTests` | low | rechazado | Es redundante, pero no hace daño |
| 35 | ciega, verificación (iteración 1) | `epic-1-context.md` y `docs/api.md` no reflejan bien `server/discover`, ni qué `code` va con cada `reason` | low | patch | Corrección directa en la documentación |
| 36 | casos límite (iteración 1) | Un rechazo de versión envuelto en una `HttpRequestException` sale como `http_error` | maybe-false | rechazado | Haría falta un servidor solo de una revisión posterior a 2026-07-28 para ver qué lanza el SDK; si ocurre, sería low |
| 37 | casos límite (iteración 1) | Un error de versión envuelto en otra excepción sale como `Other` | maybe-false | rechazado | No se ha visto que el SDK lo envuelva; sería low |
| 38 | casos límite (iteración 1) | Con la negociación, un servidor antiguo y lento puede agotar los 10 s | low | rechazado | Es un coste aceptado al quitar la versión fijada (sondeo de `server/discover`, hasta 5 s) |
| 39 | secretos (iteración 1) | Sin hallazgos | — | — | — |

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet build Holdpoint.sln && PATH=~/.dotnet:$PATH dotnet test`: todo en verde.
- `for s in tests/smoke/1-1-*.sh tests/smoke/epic-0-AC1_*.sh tests/smoke/0-3-AC6_*.sh; do bash "$s" || exit 1; done`: `OK` en cada uno.
