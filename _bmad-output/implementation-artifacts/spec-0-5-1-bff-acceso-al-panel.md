---
title: 'Historia 0.5 (1 de 3): bff con el acceso al panel'
type: 'feature'
created: '2026-12-14'
status: 'done'
baseline_commit: '80a98c7971115da6d16c67bd49976d44bd2674a2'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/docs/api.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** No hay backend del panel: nadie puede entrar con los usuarios de prueba, y sin sesión no hay forma de proteger las operaciones de las historias siguientes (FR-1, AD-14).

**Approach:** `Holdpoint.Bff` en capas (AD-21) con `POST /api/auth/login`, `POST /api/auth/logout` y `GET /api/auth/me`, cookie de ASP.NET Core con los roles como claims, claves de Data Protection en la tabla nueva `data_protection_keys` (con su `IXmlRepository`, sus consultas en `db/queries/bff/` y `SqlCatalog`), logs de Serilog y el servicio `bff` en el compose. Primera de las tres specs de la historia 0.5 (Issue #24, tickets #25 y #26); el contrato OpenAPI (AC-10) y el panel (AC-6 a AC-9) van en las siguientes.

## Boundaries & Constraints

**Always:** Versiones del Stack: `Npgsql` 10.0.3, `Dapper` 2.1.100, `Serilog.AspNetCore` 10.0.0, `Serilog.Sinks.File` 7.0.0, `Microsoft.AspNetCore.Mvc.Testing` 10.0.15, `Testcontainers.PostgreSql` 4.17.0. Capas y dependencias de AD-21 (`Controllers/`, `Presentation/`, `Transformers/`, `Services/`, `Data/`). Errores como `ProblemDetails` con `code` y `codeDesc` de `ErrorCode` (docs/api.md), desde una fábrica común; JSON en camelCase y `roles` como números de `Role`. Usuarios de `HP_USERS__n__*`: al arrancar se guarda solo el hash del `PasswordHasher`; un rol desconocido o un usuario incompleto impide arrancar. Cookie `HttpOnly`, `SameSite=Strict`, `Secure` fuera de `Development`. Todo SQL en `db/queries/bff/`, un fichero por consulta, con parámetros con nombre y comentario de cabecera en español (AD-22); conexión con el rol `hp_bff`. Logs sin cuerpos de petición ni contraseñas. Código en inglés y comentarios en español.

**Never:** Nada del contrato OpenAPI (AC-10), del panel ni de nginx. Ni roles por endpoint ni `403` más allá de lo que piden estos criterios (llegan con 0.6). Ni EF Core ni tablas de usuarios. Ninguna contraseña ni token escrito fuera de `.env.example`; las pruebas los generan al ejecutarse.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Cuerpo de login inválido | Falta `username` o `password`, o no es JSON | `400` con `code` 19 (`invalid_request`) | Sin cookie |
| Usuario o contraseña incorrectos | Usuario inexistente, o contraseña errónea | El mismo `401` con `code` 1 en los dos casos | Sin cookie; se verifica un hash también para el usuario inexistente |
| Sin sesión | Cualquier `/api` salvo `login`, sin cookie o con una inválida | `401` con `code` 13 (`unauthenticated`), nunca una redirección | — |
| Permisos de la tabla | `hp_gateway` lee `data_protection_keys` | `permission denied` | — |
| `friendly_name` repetido | Dos filas con el mismo nombre | Viola `data_protection_keys_friendly_name_key` | — |

**Decisiones (Francisco):**
- 2026-12-14: la historia 0.5 se divide en tres specs (bff, contrato OpenAPI y panel), en la misma rama `task/24-…`; esta es la primera.
- 2026-12-20: tras `logout` (AC-4), además de borrar la cookie en el navegador, el bff guarda en memoria el identificador de la sesión cerrada y rechaza esa cookie aunque se reenvíe, hasta que caduque. Tras un reinicio del bff la lista se pierde y una copia anterior volvería a valer hasta caducar; es un límite aceptado.
- La spec se mantiene entera aunque pasa de 1600 tokens, como las anteriores.

</frozen-after-approval>

## Code Map

- `docs/api.md` (Autenticación, Códigos de error) -- forma de las tres operaciones y de `ProblemDetails`; `code` 1, 13 y 19.
- `docs/modelo-datos.md#data_protection_keys` -- columnas, `clock_timestamp()` e índices con su nombre.
- `src/Holdpoint.Domain/Enums/ErrorCode.cs`, `Role.cs` -- de 0.2; `codeDesc` es el nombre en snake_case del miembro.
- `db/migrations/V001__roles.sql`, `src/Holdpoint.Data.Migrations/Migrator.cs` -- de 0.3; la nueva migración es `V002__data_protection_keys.sql`. `Migrator.Run` sirve a las pruebas de integración para preparar la base.
- `tests/Holdpoint.Data.Migrations.Tests/` -- patrón de Testcontainers con contraseñas generadas.
- `src/Holdpoint.SampleServer/Dockerfile`, `.dockerignore` -- patrón de Dockerfile `aspnet:10.0.15` con contexto en la raíz.
- `docker-compose.yml` -- añadir `bff` (red `internal`, `logs` montado, sin puertos); `.env.example` ya trae `HP_BFF_DB_PASSWORD` y los cuatro usuarios.
- `tests/smoke/lib/comun.sh` y `0-3-AC6_sin_puertos_ni_montajes.sh` -- el humo de AC-13 usa `docker compose config`; AC-6 de 0.3 sigue exigiendo cero puertos.

## Tasks & Acceptance

**Execution:**
- [x] `db/migrations/V002__data_protection_keys.sql` -- tabla, índices y `GRANT SELECT, INSERT` a `hp_bff`.
- [x] `db/queries/bff/data_protection_keys_list.sql`, `data_protection_keys_insert.sql` -- consultas del `IXmlRepository`.
- [x] `src/Holdpoint.Bff/` -- `Controllers/AuthController`, `Presentation/` (DTO), `Transformers/`, `Services/` (usuarios y autenticación), `Data/` (`SqlCatalog` con las consultas incrustadas, repositorio de claves), Serilog, `Dockerfile`; `public partial class Program`.
- [x] `tests/Holdpoint.Bff.Tests/` -- bff en memoria para AC-1 a AC-4 y AC-12; Testcontainers (`Category=Integration`) para AC-5; AC-11 sin E/S.
- [x] `tests/Holdpoint.Data.Migrations.Tests/` -- filas de la matriz sobre la tabla.
- [x] `docker-compose.yml` y `tests/smoke/0-5-AC13_bff_espera_a_migrations.sh` -- servicio `bff` y su humo.
- [x] `Holdpoint.sln` -- añadir los proyectos.

**Acceptance Criteria:**
- AC-1. Given los usuarios de prueba, when se hace `POST /api/auth/login` con credenciales correctas, then responde `200 { username, displayName, roles }` y una cookie `HttpOnly` con `SameSite=Strict`.
- AC-2. Given una contraseña o un usuario incorrectos, when se intenta entrar, then la API responde `401` con `code` 1 (`invalid_credentials`), igual en los dos casos.
- AC-3. Given una petición sin sesión, when pide `GET /api/auth/me` o `POST /api/auth/logout`, then la API responde `401` con `code` 13 (`unauthenticated`).
- AC-4. Given un usuario dentro, when hace `POST /api/auth/logout`, then responde `204` y la cookie deja de valer.
- AC-5. Given una cookie emitida con el bff sobre PostgreSQL, when se reinicia el bff, then `GET /api/auth/me` con esa cookie sigue respondiendo `200`, porque las claves están en `data_protection_keys`.
- AC-11. Given el bff, when una prueba busca SQL en los literales de C# de `src/` y compara `SqlCatalog` con `db/queries/bff/`, then no hay SQL en el código, cada fichero se usa y cada nombre usado existe.
- AC-12. Given el bff en marcha, when atiende un login, then escribe logs JSON de Serilog a la salida estándar y a un fichero diario con retención de 30 días, sin el cuerpo de la petición ni la contraseña.
- AC-13. Given `docker compose config`, when el humo lo recorre, then `bff` está en la red `internal`, monta el volumen `logs`, no publica puertos y espera a `migrations` con `service_completed_successfully`.

## Design Notes

Los criterios conservan el número de la historia 0.5; AC-2 y AC-3 cubren aquí solo la parte de la API. Configuración: `HP_USERS__0__NAME` llega como `HP_USERS:0:NAME`; la cadena de conexión se compone con `postgres`, `POSTGRES_DB`, `hp_bff` y `HP_BFF_DB_PASSWORD`. Data Protection con `SetApplicationName("Holdpoint")`, para que todas las instancias compartan las claves. Logs en `/logs/bff-.json` (volumen `logs`), rotación diaria y 30 ficheros. `SqlCatalog` carga los recursos incrustados al arrancar y falla si el código pide un nombre que no existe.

## Implementation Notes

- El autor de pruebas fijó lo que la spec no decía: `POSTGRES_HOST` para el host de la base, `HP_LOG_DIRECTORY` (por defecto `/logs`), salida estándar solo con JSON, repositorio de claves sustituible en las pruebas con `KeyManagementOptions` y consultas pedidas como `Get("nombre")`.
- AC-5 y AC-13 se vieron en rojo después, al arrancar Docker Desktop: el login respondía `404` y el compose no definía `bff`.
- Las pruebas de las filas de la matriz (`AuthMatrixTests`, `DataProtectionKeysMatrixTests`) se escribieron con la implementación ya hecha, así que no pasaron por rojo.

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | blind, edge, gap | El compose fija cuatro huecos `HP_USERS__0..3__*`: con menos usuarios en `.env` llegan vacíos y `UserStore` no arranca | medium | patch | Compose sustituye una variable que falta por `""`, y el proveedor de entorno de .NET crea la sección `HP_USERS:3` con valores vacíos, que `UserStore` rechaza como incompleta |
| 2 | blind | `login` devuelve los roles en el orden de la configuración y `/me` ordenados | low | patch | `ToResponse(ConfiguredUser)` no ordena y `ToResponse(ClaimsPrincipal)` usa `.Order()`; con `ROLES=Auditor,Admin` dan `[3,1]` y `[1,3]` |
| 3 | blind, edge | El análisis a mano de `POSTGRES_HOST` rompe los literales IPv6 y sobra | low | patch | `LastIndexOf(':')` convierte `::1` en host `:` y puerto 1; Npgsql ya admite `host:puerto` en `Host`, así que basta con borrarlo |
| 4 | gap, blind | Ninguna prueba comprueba que un usuario incompleto, un rol desconocido o un nombre repetido impidan arrancar | medium | patch (pruebas) | Verificado por la capa: ningún fichero de `tests/` nombra `UserStore` ni esos casos |
| 5 | gap | El cuerpo de `GET /api/auth/me` (`displayName`, `roles`) no se comprueba | medium | patch (pruebas) | AC-1 lee el cuerpo del login; AC-4 y AC-5 solo el estado y `username` |
| 6 | gap, blind | `Secure` fuera de `Development` sin prueba | medium | patch (pruebas) | `WebApplicationFactory` arranca en `Development`; nadie usa `UseEnvironment` |
| 7 | gap | Ningún humo comprueba que el contenedor `bff` arranca y sigue en marcha | medium | patch (pruebas) | `0-5-AC13` solo lee `docker compose config`; `up -d` acaba con 0 aunque `bff` caiga |
| 8 | blind, edge | La búsqueda de SQL de AC-11 distingue mayúsculas | low | patch (pruebas) | `SqlKeyword` no lleva `IgnoreCase`: `"select * from x"` pasa; la corrección es una opción |
| 9 | blind | AC-12 no comprueba que falte el cuerpo de la petición en los logs, solo la contraseña | low | patch (pruebas) | Un log del cuerpo con la contraseña enmascarada pasaría; basta con comprobar que no aparece la clave `"password"` |
| 10 | blind | El contenedor del bff se ejecuta como root | low | defer | Mismo patrón que `sample-server` (sin `USER`); es anterior y afecta a todos los Dockerfile |
| 11 | blind | `bff` sin `healthcheck` en el compose | low | defer | Lo necesitará nginx en la spec del panel para esperar al bff; hoy nadie depende de él |
| 12 | blind, edge | Sin usuarios configurados, el bff arranca y nadie puede entrar | low | rechazado | Improbable (la configuración sale de `.env.example`) y el arreglo añade una comprobación |
| 13 | blind, edge | Un usuario retirado o con otros roles conserva su cookie hasta 8 h | low | rechazado | Los usuarios solo cambian con un reinicio y en el MVP son fijos de `.env`; el arreglo añade lógica a `OnValidatePrincipal` |
| 14 | blind, edge | La lista de sesiones cerradas se pierde al reiniciar y no se comparte entre instancias | false | rechazado | Límite aceptado por Francisco el 2026-12-20; el compose levanta una sola instancia del bff |
| 15 | edge | Entrar con una sesión abierta deja válida la cookie anterior | low | rechazado | El panel no ofrece entrar con sesión abierta; el arreglo añade lógica |
| 16 | blind, edge | Un 500 sin manejar no sale como `ProblemDetails` con `code` | low | rechazado | El estado 500 es correcto, `ErrorCode` no tiene código de error interno y solo pasa con PostgreSQL caído |
| 17 | edge | Una fila con XML corrupto rompe la carga de todas las claves | low | rechazado | Solo el bff escribe la tabla; improbable |
| 18 | edge | `Secure` en `Production` impide la sesión por HTTP fuera de `localhost` | false | rechazado | La spec exige `Secure` fuera de `Development`, y los navegadores tratan `http://localhost` como contexto seguro |
| 19 | edge | Espacios alrededor de `NAME` en `.env` | low | rechazado | Improbable; el arreglo añade normalización |
| 20 | blind, edge | `BffFactory` no limpia las variables `HP_USERS__2..3__*` del proceso | low | rechazado | Ni la CI ni una terminal normal exportan `.env`; improbable |
| 21 | edge | AC-12 puede fallar si la prueba cruza la medianoche | low | rechazado | Ventana de milisegundos |
| 22 | edge | El lector de literales de AC-11 se pierde con comillas dentro de huecos interpolados | low | rechazado | Improbable en este código; el arreglo complica el lector |
| 23 | edge | La migración no crea índice sobre `created_at` | false | rechazado | `docs/modelo-datos.md` define solo `data_protection_keys_pkey` y `data_protection_keys_friendly_name_key`, que es lo que crea |
| 24 | blind, edge | `retainedFileCountLimit: 30` cuenta ficheros, no días | low | rechazado | Las Design Notes piden «rotación diaria y 30 ficheros»; con un fichero por día equivale |
| 25 | blind | La ruta sin `Content-Type` JSON de `ReadBodyAsync` no tiene prueba | low | rechazado | Se captura `InvalidOperationException` y responde `400`; improbable que cambie |

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet build Holdpoint.sln && PATH=~/.dotnet:$PATH dotnet test` -- expected: todo en verde, también las de integración.
- `for s in tests/smoke/*.sh; do PATH=~/.dotnet:$PATH bash "$s"; done` -- expected: todos con código 0 y sin contenedores, volúmenes ni imágenes de humo al acabar.
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».
