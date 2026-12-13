---
title: 'Servidor de ejemplo detrás de la pasarela'
type: 'feature'
created: '2026-12-13'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: 'f8ab4dc5823a5442a3df38775e9558f7cf85f1fa'
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** La demo necesita un servidor MCP real que poner detrás de la pasarela (UJ-1 a UJ-3), y que nadie pueda usarlo saltándosela (NFR-1, SM-2).

**Approach:** `Holdpoint.SampleServer`, un gestor de tareas MCP sin estado con las cinco herramientas de la tabla de Despliegue, tareas en memoria con duplicadas y `Bearer` obligatorio; en el compose, `sample-server` solo en la red `servers` y sin puertos. Historia 0.4, Issue #22, ticket #23.

## Boundaries & Constraints

**Always:** ModelContextProtocol.AspNetCore 2.4.0 con `HttpServerSessionMode.Stateless`, en `/mcp` y el puerto `8080` del contenedor; imágenes `sdk:10.0.404` y `aspnet:10.0.15`. Anotaciones exactas de la tabla: `list_tasks` `readOnlyHint: true`; `create_task` `readOnlyHint: false, destructiveHint: false`; `edit_task` sin anotaciones (ni siquiera el objeto vacío); `archive_task` y `delete_task` `readOnlyHint: false, destructiveHint: true`. Descripciones de herramientas y de parámetros, y mensajes de error, en español (AD-16); nombres de herramientas y de campos, en inglés. El token se compara con `HP_SAMPLE_SERVER_TOKEN` en tiempo constante. Pruebas de AC-1 a AC-4 en `tests/Holdpoint.SampleServer.Tests/` con `Microsoft.AspNetCore.Mvc.Testing` 10.0.15 y un cliente MCP (`ModelContextProtocol` 2.4.0), sin Docker; AC-5 es un script de humo.

**Never:** Nada de `gateway`, ni de registrar el servidor en ningún sitio, ni persistencia: las tareas viven en memoria y se reinician con el proceso. Ningún puerto publicado para `sample-server` ni red compartida con otro servicio que no sea la futura `gateway`. Ningún token escrito fuera de `.env.example`; las pruebas lo generan al ejecutarse.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Token correcto | `Authorization: Bearer <HP_SAMPLE_SERVER_TOKEN>` | Responde MCP con normalidad | — |
| Sin token, otro token u otro esquema | Cabecera ausente, distinta o `Basic …` | `401` sin cuerpo MCP | — |
| Tarea que no existe | `edit_task`, `archive_task` o `delete_task` con un `id` desconocido | Resultado con `isError: true` y «No existe la tarea {id}.» | Las tareas no cambian |
| Arranque sin token | `HP_SAMPLE_SERVER_TOKEN` vacía o ausente | El proceso no arranca y lo dice | Nunca acepta peticiones sin token |

**Decisiones (Francisco, 2026-12-13):**
- La spec se mantiene entera aunque pasa de 1600 tokens: es un único objetivo, el servidor de ejemplo y su aislamiento.

</frozen-after-approval>

## Code Map

- `docker-compose.yml` (de 0.3) -- se añaden el servicio `sample-server` y la red `servers`; `postgres` y `migrations` no cambian. `.env.example` ya tiene `HP_SAMPLE_SERVER_TOKEN`.
- `.dockerignore` y `src/Holdpoint.Data.Migrations/Dockerfile` (de 0.3) -- patrón de Dockerfile multietapa con contexto en la raíz; copiarlo.
- `tests/smoke/lib/comun.sh` (de 0.3) -- copia temporal, proyecto de compose propio, `down -v --rmi local`; el humo de AC-5 lo reutiliza.
- `tests/smoke/0-3-AC6_sin_puertos_ni_montajes.sh` -- sigue exigiendo que no haya puertos ni montajes: `sample-server` debe cumplirlo.
- `docs/validaciones/ad5-ad6/servidor/Program.cs` -- referencia de servidor MCP sin estado con `WithListToolsHandler`/`WithCallToolHandler` y `Tool` con esquema JSON. Solo referencia: no se copia su traza ni `holdpoint_session`.
- `.github/workflows/ci.yml` -- ya ejecuta las unitarias en Linux y Windows y el humo en Linux; no cambia.

## Tasks & Acceptance

**Execution:**
- [x] `src/Holdpoint.SampleServer/` -- Web con el servidor MCP en `/mcp`, el filtro `Bearer`, el almacén de tareas en memoria y `Dockerfile`; `public partial class Program` para las pruebas.
- [x] `tests/Holdpoint.SampleServer.Tests/` -- xUnit v3 con `WebApplicationFactory` y el cliente MCP sobre su `HttpClient`: AC-1 a AC-4.
- [x] `docker-compose.yml` -- servicio `sample-server` (con `HP_SAMPLE_SERVER_TOKEN`) solo en la red `servers`, que se declara; sin puertos.
- [x] `tests/smoke/0-4-AC5_sample_server_aislado.sh` -- AC-5 con `comun.sh`.
- [x] `Holdpoint.sln` -- añadir los dos proyectos.

**Acceptance Criteria:**
- AC-1. Given `sample-server` en marcha, when se pide `tools/list` con el token correcto, then devuelve exactamente `list_tasks`, `create_task`, `edit_task`, `archive_task` y `delete_task`, con las anotaciones de la tabla de la arquitectura y descripciones en español.
- AC-2. Given un `sample-server` recién arrancado, when se llama a `list_tasks`, then devuelve entre 8 y 12 tareas, con al menos dos pares de títulos duplicados.
- AC-3. Given una petición sin `Authorization: Bearer` igual a `HP_SAMPLE_SERVER_TOKEN` (ausente, distinta u otro esquema), when llega a `/mcp`, then responde `401`.
- AC-4. Given las tareas de partida, when se llaman `create_task`, `edit_task` (con `due_date`), `archive_task` y `delete_task`, then cada una cambia las tareas en memoria y `list_tasks` lo refleja.
- AC-5. Given el compose en marcha, when se intenta llegar a `sample-server` desde el host y desde un contenedor de la red `internal`, then las dos llamadas fallan; y desde un contenedor de la red `servers` sí llega (control positivo: responde `401` sin token).

## Design Notes

Una tarea: `{ "id": 3, "title": "…", "due_date": "2026-12-20" | null, "archived": false }`. `list_tasks` devuelve todas, también las archivadas, como JSON en un `TextContentBlock`; `create_task` (`title`, `due_date` opcional) devuelve la creada; `edit_task` (`id`, y `title` y/o `due_date`) la editada; `archive_task` (`id`) la marca `archived: true`; `delete_task` (`id`) la quita. Fechas en ISO `yyyy-MM-dd`. Las tareas de partida están en español, unas 10, con dos pares de títulos idénticos para UJ-2.

## Implementation Notes

- TDD en tres fases con subagentes aislados. Antes de congelar las pruebas se corrigieron dos fallos del humo de AC-5: no se creaba la red `internal`, y la prueba por la IP del contenedor habría fallado en Linux, donde el host sí llega a las IP de una red bridge sin puertos publicados.
- Con el visto bueno de Francisco, el autor de las pruebas corrigió dos líneas más del humo de AC-5. Una sonda que no conecta devuelve `000fallo` (curl imprime `000` y dispara `|| echo fallo`). Y `docker compose port` devuelve `:0` para un puerto expuesto (`EXPOSE 8080` de la imagen aspnet) pero sin publicar.
- Auditoría de la matriz: faltaban «Tarea que no existe» y «Arranque sin token». Se cubren en `SampleServerMatrixTests.cs`, fichero nuevo. Las pruebas del ensamblado van en serie (`CollectionPerAssembly`), porque las fábricas fijan `HP_SAMPLE_SERVER_TOKEN` en el entorno del proceso.
- La primera ejecución real (49161243340) falló en el humo de AC-5: con el Compose del runner, `docker compose port` devuelve `invalid IP:0` para un puerto no publicado. Dentro de la corrección de AC-5 aprobada por Francisco, el «Negativo 2» lee ahora los enlaces de puertos del contenedor con `docker inspect` (`HostConfig.PortBindings` vacío y sin `HostPort`), además de `docker compose config`.
- CI real (ejecución 49161501634, commit 8e0c327): los tres trabajos en verde. Windows, 18 pruebas; Ubuntu, 22; «Humo y secretos (Linux)» con `OK` en todos los humos de 0.2, 0.3 y 0.4 y gitleaks sin fugas. Únicas anotaciones: avisos xUnit1051 (usar `TestContext.Current.CancellationToken`) en las pruebas, que no fallan.
- Los humos de 0.3 levantan ahora también `sample-server` (el compose entero); funcionan porque `.env.example` ya trae su token.

## Review Triage Log

Capas: Blind Hunter, Edge Case Hunter, Verification Gap y Secrets Hunter. No se omite ninguna.

- Secrets Hunter: sin hallazgos.
- `medium` (patch): el token de entorno no se recortaba, y un fichero de entorno con fines de línea CRLF (Windows) dejaba un retorno de carro que daba 401 a todo. Ahora se aplica `Trim()`.
- `medium` (patch): el esquema `Bearer` distinguía mayúsculas (RFC 7235 dice que no). Ahora se compara sin distinguirlas y se recorta el valor.
- `low` (patch): el `401` iba sin `WWW-Authenticate: Bearer`.
- `low` (patch): `edit_task` sin `title` ni `due_date` respondía éxito, y un `title` en blanco se ignoraba. Ahora ambos casos son errores en español.
- `low` (patch): la fecha se validaba con la cultura del proceso; ahora con `InvariantCulture`.
- `low` (patch): el compose arrancaba `sample-server` con el token vacío si faltaba la variable; ahora usa `${…:?}`.
- `low` (patch): `ASPNETCORE_URLS` en el Dockerfile chocaba con `ASPNETCORE_HTTP_PORTS` y daba un aviso al arrancar.
- `medium` (patch): la prueba de arranque sin token pasaba con cualquier excepción, aunque se quitara la guarda. Ahora exige `InvalidOperationException` que nombre la variable, también con un token en blanco.
- `medium` (patch): AC-1 no comprobaba las descripciones de los parámetros, que AD-16 exige en español.
- `medium` (patch): la validación de entrada (título vacío, fecha mal formada, `edit_task` sin campos) y el cambio de título en `edit_task` no tenían pruebas.
- `medium` (patch): el negativo desde `internal` solo demostraba que el nombre no se resuelve. Ahora sondea también la IP de `sample-server` en la red `servers`.
- `false`: «el humo no intenta conectar desde el host». En Linux el host llega a la IP del contenedor sin puertos publicados; «desde el host» significa lo publicado, y eso se comprueba con `docker compose port` y `config`.
- `false`: si la imagen de la sonda no se descargara, los negativos pasarían. El positivo usa la misma imagen y va primero, así que fallaría antes.
- `low` (rechazado): no se puede borrar `due_date`, y archivar dos veces no avisa; ningún criterio ni UJ lo pide.
- `low` (rechazado): la fábrica de pruebas no restaura la variable de entorno; las pruebas van en serie.
- `low` (rechazado): la imagen `curlimages/curl` queda en la máquina; no es una imagen del proyecto de humo.
- `low` (rechazado): el contenedor corre como root, sin capa de `restore`, sin `restart` ni healthcheck; ningún criterio lo pide (igual que en 0.3).
- `low` (rechazado): AC-1 no exige que falten otras pistas (`idempotentHint`…); el SDK no las emite si no se fijan, y la tabla solo fija las que se comprueban.
- `false`: estado `in-review` frente a `in-progress`; es el flujo normal.

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet build Holdpoint.sln && PATH=~/.dotnet:$PATH dotnet test` -- expected: todo en verde.
- `for s in tests/smoke/*.sh; do PATH=~/.dotnet:$PATH bash "$s"; done` -- expected: todos con código 0 y sin contenedores, volúmenes ni imágenes de humo al acabar.
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».
