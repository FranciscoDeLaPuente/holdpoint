---
title: 'Historia 1.1 (2 de 3): alta y lista de servidores en el bff'
type: 'feature'
created: '2026-12-25'
status: 'done'
baseline_commit: '789089e3ef77b2acabf88b75d4d0587bad23a86a'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-1-context.md'
  - '{project-root}/docs/api.md'
  - '{project-root}/docs/openapi-objetivo.yaml'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La gateway ya registra servidores en `POST /internal/servers`, pero el panel no tiene a quién pedírselo: faltan `POST /api/servers` y `GET /api/servers` en el bff (FR-3, AD-10, AD-21).

**Approach:** `ServersController` con el rol Admin. Valida el cuerpo, llama a la gateway en `HP_GATEWAY_INTERNAL_URL` con `X-Holdpoint-Service-Key` y un plazo de 30 s, traduce sus errores a `ProblemDetails` y, tras el `201 { id }`, lee el servidor y sus herramientas con Dapper como `hp_bff` para devolver `201 Server`. El compose le pasa la clave, la URL y el plazo. Es la segunda de las tres specs de la historia 1.1 (Issue #3, ticket #83); el panel (#6) va en la siguiente.

## Boundaries & Constraints

**Always:**
- Capas de AD-21: `Controllers/ServersController`, `Presentation/` (`RegisterServerRequest`, `ServerDto`, `ToolDto`, `ServerSummaryDto`), `Transformers/ServerTransformer` (puro), `Services/` (cliente de la gateway) y `Data/` (repositorio Dapper).
- `[RequireRoles(Role.Admin)]` en el controller. Errores con `ProblemFactory`: `code`/`codeDesc` y, si la gateway los trae, `reason`/`reasonDesc`.
- Validación en el bff antes de llamar a la gateway: los tres campos presentes, de tipo cadena y no vacíos ni solo con espacios; `name` ≤ 100, `url` ≤ 2048 y `credential` ≤ 4096. Si no, `400 invalid_request` sin llamar a la gateway.
- Plazo `HP_BFF_GATEWAY_TIMEOUT_SECONDS` (30 por defecto). Sin `HP_GATEWAY_INTERNAL_URL` o `HP_SERVICE_KEY`, el bff arranca igual (el contrato se genera sin ellas) y el alta responde `503` con un error en el log.
- La credencial solo viaja en el cuerpo hacia la gateway: nunca en una respuesta, un log ni un mensaje de excepción.
- SQL solo en `db/queries/bff/`, un fichero por consulta. `hp_bff` nunca nombra `credential_encrypted`.
- Comentarios XML en español en todo lo público. Código en inglés.

**Never:**
- Nada del panel (spec 1.1.3), ni `GET /api/servers/{id}`, `tool_settings` ni la relectura (1.2 y 1.3).
- Ni escribir en `servers` o `tools` desde el bff (AD-3).
- Ni cambiar la gateway, salvo que una prueba demuestre un fallo suyo.
- Ninguna credencial ni contraseña escrita fuera de `.env.example`: las pruebas las generan.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Alta correcta | La gateway responde `201 { id }` | `201 Server` con `Location: /api/servers/{id}`, `hasCredential: true` y las herramientas activas | — |
| Error de la gateway | `422` con `code` 2, 3 o 22, o `409` con `code` 4 o 5 | Mismo estado, `code`/`codeDesc` y, si viene, `reason`/`reasonDesc` (1 a 8) | No se guarda nada (lo garantiza la gateway) |
| `400` de la gateway | Pasa la validación del bff, pero la gateway lo rechaza (URL no `http(s)`, credencial no ASCII) | `400 invalid_request` | — |
| Gateway parada | No conecta | `503 gateway_unavailable` | — |
| Gateway lenta | No responde en el plazo | `503 gateway_unavailable` al agotarse | Cancela la petición |
| Respuesta inesperada | `5xx`, `401` (clave errónea) o un `code` desconocido | `503 gateway_unavailable` | Log de error con el estado, sin cuerpo |
| Cuerpo inválido | JSON mal formado, campo ausente, vacío, de otro tipo o demasiado largo | `400 invalid_request` | No llama a la gateway |
| Sin rol Admin | Sesión de Approver o Auditor | `403 forbidden` en `POST` y `GET` | No llama a la gateway |

**Decisiones (Francisco):**
- 2026-12-25: la spec se mantiene entera, aunque pasa de 1.600 tokens.
- 2026-12-25: `Domain.ProposedPolicy` se adelanta de la historia 1.2 (su AC-1) a esta spec, para que `201 Server` devuelva cada herramienta completa, como piden el contrato y AC-14: `classificationSource: Derived` y `policySource: Proposed`, con la política propuesta de su clasificación (solo lectura y normal → permitir; destructiva y sin anotar → pedir aprobación). Sin `tool_settings` (1.2), la política efectiva es la propuesta. La 1.2 conserva `tool_settings`, `GET /api/servers/{id}` y la política efectiva con ajustes.
- 2026-12-25 (durante la revisión): todas las salidas del sistema van en inglés: mensajes de log, estados, títulos y `detail` de `ProblemDetails`, mensajes de excepción y textos del OpenAPI. En castellano quedan los comentarios y la documentación para quien desarrolla y para quien usa el producto; los textos de la interfaz, en el idioma seleccionado. Se aplica en esta spec a todo el bff y la gateway, también a lo de historias anteriores. El OpenAPI toma sus textos de atributos en inglés (`[EndpointSummary]`, `[EndpointDescription]`, `[Description]`), no de los comentarios XML, que siguen en castellano, y `docs/openapi-objetivo.yaml` y los ejemplos de `ProblemDetails` de `docs/api.md` pasan sus textos a inglés. Los textos que recibe el agente por MCP (FR-12, `declare_goal`, progreso, descripciones del servidor de ejemplo) también irán en inglés, pero fuera de esta spec.

</frozen-after-approval>

## Code Map

- `src/Holdpoint.Bff/Program.cs`: registrar el cliente de la gateway (`AddHttpClient`, con `Timeout` del plazo), el repositorio y el servicio. No exigir las variables al arrancar.
- `src/Holdpoint.Bff/Controllers/AuthController.cs`: modelo del cuerpo leído a mano (sin `[ApiController]`) para que un JSON mal formado dé nuestro `400`, y de `ProducesResponseType` con `ProblemFactory.ContentType`.
- `src/Holdpoint.Bff/Presentation/ProblemFactory.cs`: añadir la forma con `reason`/`reasonDesc` (snake_case del miembro de `ConnectionFailureReason`) y el `503`. No cambiar lo que ya hay.
- `src/Holdpoint.Bff/Controllers/RequireRolesAttribute.cs`: `[RequireRoles(Role.Admin)]`. Las pruebas de roles por endpoint de la 0.6 ya recorren todos los controllers.
- `src/Holdpoint.Bff/Data/SqlCatalog.cs`, `DataProtectionKeyRepository.cs`: patrón de repositorio con `NpgsqlDataSource` y `catalog.Get("<fichero>")`. `tests/Holdpoint.Bff.Tests/SqlCatalogTests.cs` cubre las consultas nuevas sin cambios.
- `db/migrations/V003__servers_and_tools.sql`: `hp_bff` lee `servers (id, name, url, created_at, tools_read_at)` y todo `tools`. Las consultas nuevas: `servers_list.sql` (con `toolCount` de las activas, por nombre), `servers_read.sql` (por id) y `tools_list_by_server.sql` (activas, por nombre).
- `src/Holdpoint.Gateway/Program.cs` (líneas 96-137): lo que devuelve la gateway: `201 { id }` o `application/problem+json` con `code`, `codeDesc` y quizá `reason`, `reasonDesc` y `detail` genérico; `401` sin cuerpo si la clave no vale.
- `src/Holdpoint.Domain/ToolClassifier.cs`: modelo de clase estática de `Domain` para `ProposedPolicy`.
- `src/Holdpoint.Domain/Enums/` (`Classification`, `ClassificationSource`, `Policy`, `PolicySource`, `ConnectionFailureReason`, `ErrorCode`): ya existen.
- `src/Holdpoint.Bff/Controllers/OpenApi/` y `tests/Holdpoint.Bff.Tests/OpenApiContractTests.cs`: el contrato generado ya trae los enumerados y `ProblemDetails`; `docs/openapi.yaml` se regenera con `HP_UPDATE_OPENAPI=1`.
- `tests/Holdpoint.Bff.Tests/BffFactory.cs`, `RoleProbes.cs` (`RoleUsers`), `LoggingTests.cs`, `DataProtectionPersistenceTests.cs`: bff en memoria, usuarios por rol, captura de logs y PostgreSQL de Testcontainers con `Migrator.Run`. `BffFactory` no fija las variables de la gateway: las pruebas nuevas las ponen.
- `tests/Holdpoint.Gateway.Tests/` (servidores falsos en Kestrel `127.0.0.1:0`): modelo del doble de la gateway.
- `docker-compose.yml` (servicio `bff`), `.env.example` (ya trae `HP_SERVICE_KEY`, `HP_GATEWAY_INTERNAL_URL` y `HP_BFF_GATEWAY_TIMEOUT_SECONDS`), `tests/smoke/1-1-AC1_alta_del_servidor_de_ejemplo.sh` y `lib/comun.sh`: el humo nuevo sigue su patrón, por el panel en `127.0.0.1:8081/api`.

## Tasks & Acceptance

**Execution:**
- [x] `src/Holdpoint.Domain/ProposedPolicy.cs`: `ProposedPolicy.For(Classification)`, documentado; pruebas en `tests/Holdpoint.Domain.Tests/`.
- [x] `db/queries/bff/servers_list.sql`, `servers_read.sql`, `tools_list_by_server.sql`: las tres lecturas, con comentario en español y parámetros con nombre.
- [x] `src/Holdpoint.Bff/Data/ServerRepository.cs`: lista, servidor por id y sus herramientas activas.
- [x] `src/Holdpoint.Bff/Services/GatewayClient.cs`: `POST /internal/servers` con la clave, el plazo y la traducción de la respuesta a un resultado (id, error con `code`/`reason`, o no disponible).
- [x] `src/Holdpoint.Bff/Presentation/` y `Transformers/ServerTransformer.cs`: DTO y transformación pura de filas a `ServerDto`, `ToolDto` y `ServerSummaryDto`.
- [x] `src/Holdpoint.Bff/Controllers/ServersController.cs`: `POST` y `GET /api/servers`, validación y `ProducesResponseType` de cada respuesta del objetivo.
- [x] `src/Holdpoint.Bff/Program.cs` y `Presentation/ProblemFactory.cs`: registro y errores.
- [x] `docker-compose.yml`: `HP_SERVICE_KEY`, `HP_GATEWAY_INTERNAL_URL` y `HP_BFF_GATEWAY_TIMEOUT_SECONDS` en `bff`.
- [x] `docs/openapi.yaml` (regenerado) y, si hace falta, `docs/openapi-objetivo.yaml`: cada diferencia de `POST /api/servers` resuelta y anotada en Implementation Notes.
- [x] `tests/Holdpoint.Bff.Tests/`: doble de la gateway en Kestrel `127.0.0.1:0` (graba cabeceras y cuerpo, responde lo que se le pida o se cuelga), pruebas en memoria y de integración, y las filas de la matriz.
- [x] `tests/smoke/1-1-AC1b_alta_por_el_bff.sh`: alta de extremo a extremo por el panel.
- [x] Revisión, #2: `ServersController.cs`, DTO y `Program.cs`: el cuerpo de `POST /api/servers` sale obligatorio y con `$ref` directo a `RegisterServerRequest`, sin la descripción de `cancellationToken`, y `toolCount` como `integer`; las demás diferencias con el objetivo se resuelven en el código o se anotan como aceptadas.
- [x] Revisión, #3 a #5: sin configuración de la gateway, `503`; plazo por defecto de 30 s; un `Content-Type` que no es JSON da `400 invalid_request`.
- [x] Revisión, #6: la regla de Serilog de `HttpClient` solo para el cliente de la gateway.
- [x] Idioma: salidas del bff y de la gateway en inglés, textos del OpenAPI con atributos en inglés, y `docs/openapi-objetivo.yaml` y los ejemplos de `docs/api.md` en inglés.

**Acceptance Criteria:** conservan el número de la historia 1.1 y cubren solo la parte del bff.
- AC-1. Given PostgreSQL con las migraciones y un doble de la gateway que inserta «Gestor de tareas» con cinco herramientas (una retirada más) y responde `201 { id }`, when un Admin hace `POST /api/servers`, then responde `201` con `Location: /api/servers/{id}` y un `Server` con `id`, `name`, `url`, `hasCredential: true`, `toolsReadAt` y las cinco activas con `id`, `name`, `description`, `classification`, `classificationSource` 1 (`Derived`), `policy` (la propuesta) y `policySource` 1 (`Proposed`), sin ningún campo con la credencial.
- AC-1b. Given el compose con `sample-server`, when se entra como `admin` y se hace `POST /api/servers` por `127.0.0.1:8081/api` con «Gestor de tareas», `http://sample-server:8080/mcp` y su token, then responde `201` con cinco herramientas, sin la credencial en la respuesta.
- AC-1c. Given cada `Classification`, when `ProposedPolicy.For` la evalúa, then `ReadOnly` y `Normal` dan `Allow`, y `Destructive` y `Unannotated` dan `RequireApproval` (AC-1 de la historia 1.2, adelantado).
- AC-2 a AC-6. Given un doble de la gateway que responde `422` con `code` 2 y cada `reason` de 1 a 5, 7 y 8, `code` 3 con `reason` 6, `code` 22 sin `reason`, o `409` con `code` 4 o 5, when se registra, then el bff responde el mismo estado con su `code`, `codeDesc`, `reason` y `reasonDesc` en `application/problem+json`, y no añade `reason` al 22.
- AC-7. Given un alta (correcta o fallida), when se recorren la respuesta y los logs del bff (salida estándar y fichero), then la credencial no aparece; y la petición a la gateway lleva `X-Holdpoint-Service-Key` con `HP_SERVICE_KEY` y la credencial en el cuerpo.
- AC-9. Given `HP_GATEWAY_INTERNAL_URL` hacia un puerto cerrado, o un doble que no responde en `HP_BFF_GATEWAY_TIMEOUT_SECONDS` (1 en la prueba), when se registra, then responde `503 gateway_unavailable`, en el segundo caso tras el plazo y antes de su doble.
- AC-10. Given un cuerpo mal formado, sin un campo, con uno vacío o de otro tipo, o con 101, 2049 o 4097 caracteres, when se registra, then responde `400 invalid_request` y el doble no recibe ninguna petición; con 100, 2048 y 4096 sí la recibe.
- AC-11. Given dos servidores en la base, uno con una herramienta retirada, when un Admin hace `GET /api/servers`, then recibe `[{ id, name, url, toolCount, toolsReadAt }]` por nombre, con `toolCount` solo de las activas y sin la credencial; sin servidores, `[]`.
- AC-13. Given un Approver o un Auditor, when llama a `POST` o `GET /api/servers`, then recibe `403` con `code` 12 y el doble no recibe ninguna petición.
- AC-14. Given el documento generado, when se compara `POST /api/servers` con `docs/openapi-objetivo.yaml`, then coinciden la ruta, el cuerpo (campos, obligatorios y longitudes), las respuestas 201, 400, 401, 403, 409, 422 y 503 con sus tipos de contenido, y los esquemas `Server` y `Tool`.
- AC-18. Given las pruebas del repositorio del bff, when se ejecutan, then llevan `Category=Integration` y usan PostgreSQL 18 de Testcontainers.

## Design Notes

- Tras el `201` de la gateway, el bff lee con su propia conexión: la gateway ya hizo `COMMIT`. Si la lectura no encuentra el servidor, es un fallo interno (500), no un `503`.
- La respuesta inesperada de la gateway va a `503` porque, para quien registra, el efecto es el mismo («No se pudo llegar a la pasarela. No se ha guardado nada.»), y la gateway no guarda nada si no responde `201`.
- El doble de la gateway es un servidor HTTP real: así las pruebas cubren la cabecera, el cuerpo, el puerto cerrado y el plazo sin conocer las clases internas del bff.

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet build Holdpoint.sln && PATH=~/.dotnet:$PATH dotnet test`: todo en verde, sin avisos CS1591.
- `bash tests/smoke/1-1-AC1b_alta_por_el_bff.sh && bash tests/smoke/0-5-AC13_bff_espera_a_migrations.sh`: `OK` en cada uno.

## Implementation Notes

- Contrato de `POST /api/servers` (AC-14, revisión #2): los DTO salen sin el sufijo `Dto` (`CreateSchemaReferenceId`), para que `ServerDto` y `ToolDto` sean `Server` y `Tool`. Resuelto en el código: el cuerpo es obligatorio, con `$ref` directo y solo `application/json`; `toolCount` es `integer`; los textos salen en inglés de `[EndpointSummary]`, `[EndpointDescription]` y `[Description]` (`EnglishTextTransformers.cs`), y nunca de los comentarios XML. Aceptado a conciencia, sin cambiar el objetivo: el generado no declara la cabecera `Location` de la 201 (el bff sí la envía y el panel usa el `id` del cuerpo), ni `format: uri`, `writeOnly`, `additionalProperties: false` ni los ejemplos. Son anotaciones de documentación que el generador de ASP.NET Core no produce desde los tipos, y añadirlas exigiría un transformador por campo sin cambiar el comportamiento.
- Cuerpo con `[FromBody]` y `ModelState` (sin `[ApiController]`) para que el generador declare `requestBody`; los límites van como `MinLength`/`MaxLength` en `RegisterServerRequest`.
- Dapper recibe `timestamptz` como `DateTime`; las filas lo llevan así y `ServerTransformer` lo pasa a `DateTimeOffset` UTC.
- Serilog sube a `Fatal` solo la categoría `System.Net.Http.HttpClient.GatewayClient` (revisión #6): `GatewayClient` ya registra sus fallos (tipo y estado, sin mensajes de excepción ni cuerpos).
- Auditoría de la matriz: las filas «`400` de la gateway» y «Respuesta inesperada» no tenían prueba. Las escribió el autor de pruebas con la implementación ya hecha (`ServerMatrixTests.cs`), así que no pasaron por rojo. Suite: 114 de 114, y los humos de la historia en verde.

- `Content-Type` que no es JSON (revisión #5): el atributo `RequireJsonBody` responde `400 invalid_request` antes de enlazar el cuerpo. El implementador lo había puesto como `IResourceFilter` en el propio controlador: sus métodos públicos pasaban a ser acciones, y al generar el contrato el explorador de la API recorría sin fin `ResourceExecutingContext`. Eso agotaba la memoria al compilar y en cada prueba del contrato, y tumbó la WSL varias veces. Se localizó ejecutando las pruebas con `systemd-run -p MemoryMax=2G`.
- Idioma: las salidas del bff, de la gateway y de `ProposedPolicy` pasan a inglés, igual que los textos de `docs/openapi-objetivo.yaml` y el ejemplo de `ProblemDetails` de `docs/api.md`. Las pruebas `Idioma_*` barren los literales del código y el contrato generado.
- `Revision_2` comparaba `required` con el booleano `true`, pero YamlDotNet lo lee como texto. La corrigió el autor de pruebas con el visto bueno de Francisco (2026-12-25). Los hashes de las pruebas congeladas se perdieron con el reinicio de la máquina y se rehicieron con los ficheros vigentes, comprobados antes del reinicio.
- Suite completa, proyecto a proyecto y con tope de memoria: 121 de 121.

## Spec Change Log

- **2026-12-25, revisión.** Norma nueva de Francisco durante la revisión: las salidas del sistema van en inglés (decisión en el bloque congelado). Cambios: cuatro tareas de revisión (hallazgos #2 a #6 y el idioma). No hay vuelta atrás del código: los hallazgos son `patch` y la norma se aplica sobre lo implementado. KEEP: la arquitectura del bff (controller, `GatewayClient`, repositorio y transformer), la traducción de errores y todas las pruebas congeladas, que no comprueban textos en castellano.

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | ciega | El bff da 503 «nada guardado» a los 30 s mientras la gateway puede guardar después (10 s + 120 s) | false | — | `HP_GATEWAY_SERVER_TIMEOUT_SECONDS` es del reenvío de la épica 3, no del alta. El alta dura como mucho 10 s más la inserción, y la gateway pasa `RequestAborted` a `RegisterAsync`, así que si el bff corta, la transacción se cancela |
| 2 | ciega, casos límite, verificación | El contrato generado de `POST /api/servers` no coincide con el objetivo y AC-14 no lo detecta: cuerpo `oneOf [null, RegisterServerRequest]` sin `required: true`, `description` del cuerpo copiada de `cancellationToken`, `toolCount` publicado como `integer \| string`, sin la cabecera `Location`, y sin `format: uri`, `writeOnly` ni `additionalProperties: false`, ninguno resuelto a conciencia | medium | patch (implementador y autor de pruebas) | Comprobado en `docs/openapi.yaml`. AC-14 pide resolver cada diferencia; Implementation Notes solo las enumera. Se arreglan en el código el cuerpo, la descripción y `toolCount`, y el resto se anota como aceptado. Prueba nueva, sin tocar la congelada |
| 3 | verificación, ciega | Sin `HP_GATEWAY_INTERNAL_URL` o `HP_SERVICE_KEY`, el 503 no tiene prueba; quitar la guarda daría 500 | medium | patch (autor de pruebas) | Ninguna prueba hace `POST` sin `GatewayEnv` (hueco ya verificado por la capa) |
| 4 | verificación, ciega | El plazo de 30 s por defecto no lo fija ninguna prueba | low | patch (autor de pruebas) | AC-9 solo usa 1 s; quitar el valor por defecto dejaría los 100 s de `HttpClient`. La prueba es directa (leer el `Timeout` del cliente) |
| 5 | casos límite | `[Consumes("application/json")]` hace que un `Content-Type` que no es JSON dé un 415 sin `ProblemDetails`, fuera del contrato | medium | patch (autor de pruebas e implementador) | Pasó lo mismo en la gateway (spec 1.1.1, triaje #2); debe dar `400 invalid_request` |
| 6 | ciega | Subir a `Fatal` todo `System.Net.Http.HttpClient` quita los logs de cualquier cliente futuro | low | patch | La corrección es directa: limitar la regla a la categoría del cliente de la gateway |
| 7 | casos límite | Un `HP_BFF_GATEWAY_TIMEOUT_SECONDS` enorme hace que el setter de `Timeout` lance | low | rechazado | Configuración absurda; la corrección añade una guarda |
| 8 | casos límite, ciega | Si la lectura tras el `201` falla, sale un 500 sin `ProblemDetails`, y el reintento da 409 | low | rechazado | La spec decide que es un 500 (Design Notes); la gateway ya hizo `COMMIT` y la lectura como `hp_bff` solo falla si cae la base |
| 9 | casos límite, ciega | Un `201` sin `id` legible da 503 «nada guardado» | low | rechazado | La gateway siempre devuelve `{ id }` (`Program.cs:114`); haría falta una gateway rota |
| 10 | casos límite | Un 422 `server_unreachable` sin `reason` válido pierde el motivo en silencio | low | rechazado | La gateway siempre pone `reason` con `code` 2 y 3; añadirlo exige otra rama |
| 11 | casos límite | Una URL base con ruta y sin barra final cambia la ruta de `internal/servers` | low | rechazado | `HP_GATEWAY_INTERNAL_URL` es `http://gateway:8090` en `.env.example`; la corrección añade una rama |
| 12 | casos límite | Un esquema que no es `http(s)` en `HP_GATEWAY_INTERNAL_URL` da 500 | low | rechazado | Configuración errónea poco probable; añade una guarda |
| 13 | casos límite | Una `HP_SERVICE_KEY` con CR/LF lanza `FormatException` y da 500 | low | rechazado | Configuración errónea poco probable; añade una captura |
| 14 | casos límite | Puerto liberado y reutilizado: AC-9 puede fallar de forma intermitente | low | rechazado | Es muy poco probable, como en la gateway (spec 1.1.1, triaje #23) |
| 15 | ciega | El bff no comprueba que la URL sea `http(s)` absoluta ni recorta el nombre | false | — | Decisión de la matriz: la gateway valida y recorta, y el bff traduce su `400` (`Matriz_400_de_la_gateway_da_400_invalid_request`) |
| 16 | ciega | Faltan pruebas de `url` y `credential` solo con espacios | low | rechazado | El código las rechaza (`IsNullOrWhiteSpace`); se cubre `name`, el mismo camino |
| 17 | ciega | Una clasificación desconocida en `tools` hace que `ProposedPolicy.For` lance y dé 500 | low | rechazado | Solo la gateway escribe `derived_classification`, con `ToolClassifier`; lanzar ante un valor imposible es lo correcto |
| 18 | ciega | Sin prueba de 401 en `/api/servers` ni del tipo de contenido del 403 | low | rechazado | La política por defecto y `OnRedirectTo*` ya los cubren las pruebas de la 0.5 y la 0.6 para todo controller |
| 19 | ciega | La comprobación de AC-14 no mira `format`, los valores de los enumerados ni `nullable` | low | rechazado | Los enumerados ya los fija `OpenApiContractTests.AC10d` con `EnumSchemaTransformer`; lo relevante del cuerpo va en el #2 |
| 20 | ciega | El humo AC-1b no comprueba la clasificación ni el 409 de extremo a extremo | low | rechazado | AC-1b solo pide 201, cinco herramientas y la ausencia de la credencial; el resto lo cubren las pruebas del bff y de la gateway |
| 21 | ciega | `Snake` duplicado en el doble de la gateway | low | rechazado | Es soporte de pruebas; coincide con los nombres actuales |
| 22 | ciega | La traducción no comprueba el `Content-Type` del 201 ni prueba un 201 mal formado | low | rechazado | Igual que el #9: haría falta una gateway rota |
| 23 | secretos | Sin hallazgos | — | — | — |
