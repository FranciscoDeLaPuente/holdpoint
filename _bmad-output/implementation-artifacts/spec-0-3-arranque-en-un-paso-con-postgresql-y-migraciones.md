---
title: 'Arranque en un paso con PostgreSQL y migraciones'
type: 'feature'
created: '2026-12-13'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: 'e0c4431d17c277a4db82e3e70be9a08920a8584b'
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** No hay forma de arrancar Holdpoint: faltan el compose, la base de datos, el ejecutable que la migra y el `.env.example` con el que quien evalúa lo levanta sin ayuda (SM-4).

**Approach:** `docker-compose.yml` en la raíz con `postgres` 18 y `migrations` (`Holdpoint.Data.Migrations`, DbUp), la primera migración `V001__roles.sql` con `hp_gateway` y `hp_bff`, `.env.example` completo con valores `prueba-`, y las pruebas de humo e integración que la CI de Linux ya ejecuta. Historia 0.3, Issue #19, tickets #20 (BD) y #21 (Backend).

## Boundaries & Constraints

**Always:** Versiones del Stack: `postgres:18`, `mcr.microsoft.com/dotnet/sdk:10.0.404` y `runtime:10.0.15`, `dbup-postgresql` 7.0.1, `Npgsql` 10.0.3 y `Testcontainers.PostgreSql` 4.17.0. Las migraciones van incrustadas en el ejecutable desde `db/migrations/` (sin montar carpetas) y se aplican con `JournalToPostgresqlTable("public", "schema_versions")`. Las contraseñas de los roles llegan solo como variables de DbUp leídas de `HP_GATEWAY_DB_PASSWORD` y `HP_BFF_DB_PASSWORD`. `migrations` se conecta con `POSTGRES_USER`/`POSTGRES_PASSWORD` y termina con 0 si todo va bien, y con un código distinto de 0 si algo falla. `.env.example` lleva todas las variables de la tabla de Despliegue de la arquitectura; las secretas, con valores `prueba-` de poca entropía. Las pruebas de integración llevan el trait `Category=Integration`. Código en inglés y comentarios en español; el SQL lleva el comentario de cabecera en español de AD-22.

**Never:** Ni Claude Code ni los scripts tocan el fichero de entorno local del repositorio: el humo trabaja sobre una copia temporal del repositorio, donde hace la copia de `.env.example`, con su propio nombre de proyecto de compose, y la borra al acabar (`down -v`). Nada de `redis`, `gateway`, `bff`, `panel`, `sample-server` ni tablas de negocio: llegan con sus historias. Ningún puerto publicado, ninguna carpeta del proyecto montada, ninguna contraseña escrita en `db/`, en el compose o en el código. `.gitleaks.toml` no gana exclusiones.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Primer arranque | Volumen nuevo, `.env` copiado de `.env.example` | `postgres` sano; `migrations` aplica `V001` y sale con 0 | — |
| Segundo arranque | Migraciones ya aplicadas | `migrations` no aplica nada y sale con 0; `schema_versions` sin duplicados | — |
| Base inaccesible o migración con error | `POSTGRES_PASSWORD` incorrecta o SQL inválido | `migrations` sale con código ≠ 0 y escribe el error | `gateway` y `bff` no arrancarán (`service_completed_successfully`) |
| Falta una contraseña de rol | `HP_GATEWAY_DB_PASSWORD` vacía | `migrations` sale con código ≠ 0 sin crear roles | Mensaje que nombra la variable que falta |

**Decisiones (Francisco, 2026-12-13):**
- Docker Desktop tiene activa la integración con WSL (comprobado: servidor 29.9.2, Compose v5.6.1): el ciclo TDD, el humo y Testcontainers se ejecutan en local.
- La spec se mantiene entera aunque pasa de 1600 tokens: es un único objetivo, arrancar con un comando.

</frozen-after-approval>

## Code Map

- `Holdpoint.sln`, `Directory.Build.props`, `global.json` -- de 0.2; se añaden los dos proyectos nuevos a la solución.
- `.github/workflows/ci.yml` -- de 0.2: el trabajo `linux` ya ejecuta `tests/smoke/*.sh` y `build-test` ejecuta en Ubuntu las de integración (Windows las excluye). No hace falta otro trabajo; solo comprobar que el runner tiene Docker Compose (lo trae `ubuntu-latest`).
- `tests/smoke/0-2-AC1_compila_y_prueba.sh` -- ejecuta `dotnet test` completo en una copia temporal: con esta historia incluye las de integración (necesita Docker). Patrón de copia temporal a reutilizar (`git ls-files -co --exclude-standard`).
- `.gitignore` -- ya ignora `.env` y `.env.*` salvo `.env.example`; AC-7 lo comprueba, no se toca.
- `.gitleaks.toml` -- excluye `^prueba-[a-z0-9-]+$`; los valores de `.env.example` deben encajar en ese patrón.
- `ARCHITECTURE-SPINE.md` («Despliegue», tabla de variables; AD-3, AD-12, AD-15, AD-22) -- fuente de las variables y de la forma del compose.

## Tasks & Acceptance

**Execution:**
- [x] `db/migrations/V001__roles.sql` -- roles `hp_gateway` y `hp_bff` con `LOGIN` y contraseña `$HP_GATEWAY_DB_PASSWORD$`/`$HP_BFF_DB_PASSWORD$`, `CONNECT` en la base actual y `USAGE` en `public`.
- [x] `src/Holdpoint.Data.Migrations/` -- consola con DbUp: `Migrator.Run(connectionString, variables)` reutilizable por las pruebas y `Program` que lee las variables de entorno; `Dockerfile` multietapa con contexto en la raíz.
- [x] `tests/Holdpoint.Data.Migrations.Tests/` -- xUnit v3 + Testcontainers (`postgres:18`), trait `Category=Integration`: AC-2 y AC-3.
- [x] `docker-compose.yml` -- `postgres` (healthcheck `pg_isready`, `POSTGRES_INITDB_ARGS` de UTF8 e ICU `und`, `pgdata` en `/var/lib/postgresql`) y `migrations` (`depends_on: service_healthy`); red `internal`; volúmenes `pgdata` y `logs`.
- [x] `.env.example` -- todas las variables de la tabla de Despliegue; cuatro usuarios (`admin` Admin, `responsable` Approver, `auditor` Auditor, `todo` con los tres) y el agente `claude-code-dev`.
- [x] `tests/smoke/` -- un script por AC-1, AC-4, AC-5, AC-6, AC-7 y AC-8, con un ayudante común para la copia temporal y el proyecto de compose.

**Acceptance Criteria:**
- AC-1. Given un clon limpio y la copia de `.env.example`, when se ejecuta `docker compose up -d` desde la raíz, then `postgres` queda sano y `migrations` termina con código 0.
- AC-2. Given la primera migración, when se aplica con variables de DbUp, then existen `hp_gateway` y `hp_bff`, cada uno se conecta con su contraseña, y ninguna de las dos contraseñas aparece en `db/`.
- AC-3. Given las migraciones aplicadas, when el migrador se ejecuta otra vez, then no aplica nada, termina bien y `public.schema_versions` registra cada fichero una sola vez.
- AC-4. Given un volumen `pgdata` nuevo, when arranca `postgres`, then la base de datos usa UTF8 y el proveedor ICU con `und`.
- AC-5. Given una fila escrita en la base, when se ejecutan `docker compose down` y `docker compose up -d`, then la fila sigue ahí.
- AC-6. Given `docker compose config`, when el humo lo recorre, then ningún servicio publica puertos salvo `gateway:8080` y `panel:8081`, y ninguno monta carpetas del proyecto.
- AC-7. Given `.env.example`, when el humo lo recorre, then cada variable secreta de la tabla de la arquitectura existe con un valor que empieza por `prueba-`, y el fichero de entorno local está en `.gitignore`.
- AC-8. Given `.github/workflows/ci.yml`, when se inspecciona, then el trabajo de Linux ejecuta todos los scripts de `tests/smoke/` sin ignorar fallos; y la ejecución real en GitHub lo confirma.

## Design Notes

DbUp sustituye `$NOMBRE$` por texto, así que la contraseña va entre comillas en el SQL (`PASSWORD '$HP_GATEWAY_DB_PASSWORD$'`); el `CONNECT` usa `current_database()` dentro de un bloque `DO` con `format('%I')`. Variables secretas para AC-7: `POSTGRES_PASSWORD`, `HP_GATEWAY_DB_PASSWORD`, `HP_BFF_DB_PASSWORD`, `HP_SERVICE_KEY`, `HP_GATEWAY_CREDENTIAL_KEY`, `HP_AGENTS__0__TOKEN`, `HP_USERS__{0..3}__PASSWORD` y `HP_SAMPLE_SERVER_TOKEN`. Nombres de los scripts: `tests/smoke/0-3-AC<n>_<descripcion>.sh`.

## Implementation Notes

- TDD en tres fases con subagentes aislados. AC-8 estuvo en verde desde la fase Red: el trabajo `linux` de la 0.2 ya recorre `tests/smoke/*.sh`; su confirmación es la ejecución real en GitHub.
- Con el visto bueno de Francisco, el autor de las pruebas corrigió el humo de AC-4: la consulta concatenaba `datlocprovider` (tipo `"char"`) sin `::text` y PostgreSQL 18 la rechazaba.
- Auditoría de la matriz: faltaban las filas «Base inaccesible o migración con error» y «Falta una contraseña de rol». Se cubren en `MigratorMatrixTests.cs`, fichero nuevo, sin tocar las pruebas congeladas.
- `Migrator.Run` devuelve los scripts aplicados (lo eligió el autor de las pruebas para comprobar AC-3). El bloque `DO` de `V001` usa `$$`, porque DbUp tomaba `$body$` por una variable. Los `DISPLAY_NAME` de `.env.example` van entre comillas porque llevan espacios.
- `HP_OLLAMA_MODEL=qwen3:8b` es un valor provisional: la arquitectura lo fija con SM-3.
- La primera ejecución real (49144110913) falló en Windows: `Holdpoint.Data.Migrations.Tests` solo tiene pruebas de integración y, al excluirlas, Microsoft Testing Platform sale con el código 8 («Zero tests ran»). `ci.yml` ignora ese código solo en Windows (`--ignore-exit-code 8`); en Linux se ejecuta todo sin excepciones.
- CI real (ejecución 49144355535, commit e107314): los tres trabajos en verde y sin anotaciones. Windows, 3 pruebas; Ubuntu, 7 (las de integración con Testcontainers incluidas); «Humo y secretos (Linux)» con `OK` de AC-1 a AC-8 de 0.3, los de 0.2 y gitleaks sin fugas. Confirma AC-8.

## Review Triage Log

Capas: Blind Hunter, Edge Case Hunter, Verification Gap y Secrets Hunter. No se omite ninguna.

- `medium` (patch): el healthcheck y `esperar_postgres` usaban `pg_isready` por el socket, que responde mientras corre el servidor temporal de initdb, sin TCP; `migrations` podía fallar de forma intermitente. Ahora llevan `-h 127.0.0.1`.
- `medium` (patch): DbUp sin transacción; un fallo a mitad de `V001` dejaba `hp_gateway` creado sin anotar y bloqueaba todas las ejecuciones siguientes. `.WithTransactionPerScript()`.
- `medium` (patch): una contraseña con comilla simple rompía `CREATE ROLE`, porque DbUp sustituye texto. `Migrator.Run` duplica las comillas.
- `medium` (patch): sin `.dockerignore`, el contexto de construcción enviaba al daemon el fichero de entorno local, `.git` y los `bin/`/`obj/` del host, que además entraban en la etapa de build. Se añade.
- `medium` (patch): el humo de AC-1 daba por buena una imagen sin migraciones («Migraciones aplicadas: 0»). Ahora exige los dos roles y la fila de `V001` en `schema_versions`.
- `low` (patch): contraseñas literales `prueba-…` en las pruebas de integración; AD-24 no las admite ni en las pruebas. Ahora se generan en cada ejecución.
- `low` (patch): cada ejecución del humo dejaba una imagen `hp-humo-*`; `limpiar` usa `--rmi local`.
- `low` (patch): los scripts de humo nuevos no tenían permiso de ejecución, a diferencia de los de 0.2.
- `medium` (defer): ninguna prueba ejecuta `Program` por el camino de error para ver el código ≠ 0 (a `deferred-work.md`).
- `low` (rechazado): un cambio posterior de `HP_*_DB_PASSWORD` no se aplica a los roles ya creados; es inherente a migrar una sola vez y no lo pide ningún criterio.
- `low` (rechazado): la contraseña sustituida aparecería en el log de postgres si `CREATE ROLE` fallara; con la transacción por script y valores de prueba locales es improbable.
- `false`: faltan `REVOKE CONNECT … FROM PUBLIC` y `ALTER DEFAULT PRIVILEGES`; AD-3 pone los `GRANT` en la migración de cada tabla y ningún criterio pide restringir `PUBLIC`.
- `low` (rechazado): AC-7 comprueba el prefijo y no la regex de gitleaks; los valores actuales encajan, y gitleaks lo detectaría en el commit y en CI.
- `low` (rechazado): AC-7 no comprueba las variables no secretas; ningún criterio lo pide.
- `low` (rechazado): AC-6 no detecta `network_mode: host`, rangos de puertos ni montajes por `configs`/`secrets`; nada de eso existe en el compose.
- `false`: `esperar_migraciones` devuelve 0 con timeout; los llamadores comparan la salida con «0».
- `low` (rechazado): la copia temporal incluye ficheros sin versionar; igual que en 0.2, y la CI parte de un clon limpio.
- `false`: estado `in-review` frente a `in-progress` en sprint-status y volumen `logs` sin usar; es el flujo normal, y la spec pide declarar `logs`.
- `false`: orden de `V1000` frente a `V999`; no aplica en este proyecto.
- `low` (rechazado): contenedor en estado `dead` o `.env.example` con variables duplicadas; improbable.
- `low` (rechazado): la imagen de ejecución corre como root; ningún criterio lo pide.

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet build Holdpoint.sln && PATH=~/.dotnet:$PATH dotnet test` -- expected: todo en verde, también las de integración.
- `for s in tests/smoke/*.sh; do PATH=~/.dotnet:$PATH bash "$s"; done` -- expected: todos con código 0 y sin contenedores ni volúmenes de humo al acabar.
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».
