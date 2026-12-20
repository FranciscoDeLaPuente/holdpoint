---
title: 'Historia 0.5 (2 de 3): contrato OpenAPI del bff'
type: 'feature'
created: '2026-12-20'
status: 'done'
baseline_commit: 'f11dfb709e2cb7bb150cc646ddecc28dbe9ac6f0'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/_bmad-output/implementation-artifacts/spec-0-5-1-bff-acceso-al-panel.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** `docs/openapi.yaml` está escrito a mano y nada lo ata al bff: el contrato publicado y el código pueden decir cosas distintas sin que nadie lo note (AD-20, AC-10 de la historia 0.5).

**Approach:** El bff genera el documento OpenAPI 3.1 con `Microsoft.AspNetCore.OpenApi` y dos transformadores (enumerados como enteros con `x-enum-varnames`; errores como `ProblemDetails` con `code` y `codeDesc`), lo escribe en `docs/openapi.yaml` al compilar, una prueba de contrato lo compara (y lo reescribe con `HP_UPDATE_OPENAPI=1`) y el hook `pre-commit` rechaza el commit que deja el contrato cambiado sin añadir. Segunda de las tres specs de la historia 0.5 (Issue #24, ticket #26), en la rama `task/24-entrar-en-el-panel`.

## Boundaries & Constraints

**Always:** Versiones del Stack: `Microsoft.AspNetCore.OpenApi` y `Microsoft.Extensions.ApiDescription.Server` 10.0.15. El documento sale del código: los tipos de `Presentation/` y los atributos de respuesta de los controllers; nunca se edita a mano. Los enumerados se describen con los nombres y valores de `Holdpoint.Domain` (AD-9), por reflexión, sin listas copiadas. Errores con `application/problem+json`. Mensaje del hook literal: «El contrato OpenAPI ha cambiado: revísalo y añádelo». El hook nunca añade el fichero por su cuenta. Las reglas del hook viven en `.githooks/convenciones.py`. Código en inglés y comentarios en español.

**Never:** Ni el panel ni nginx. No se toca `docs/api.md` ni el contenido de los endpoints de `docs/openapi-objetivo.yaml`, salvo el nombre de la cookie. No se publica el documento en el compose: el endpoint OpenAPI solo existe en `Development`. Ni endpoints, roles ni `403` nuevos.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Commit del bff con el contrato sin añadir | Cambio preparado en `src/Holdpoint.Bff/` y `docs/openapi.yaml` modificado sin preparar | Commit rechazado con el mensaje literal | Código distinto de 0 |
| Commit de `Domain` con el contrato sin añadir | Igual, con el cambio en `src/Holdpoint.Domain/` | Commit rechazado | Código distinto de 0 |
| Contrato añadido | Cambio en el bff y `docs/openapi.yaml` preparado | Commit aceptado | — |
| Commit que no toca el bff ni `Domain` | Solo `docs/`, con `docs/openapi.yaml` modificado sin preparar | Commit aceptado | — |
| Compilación en la CI o en un contenedor | `CI=true` o `DOTNET_RUNNING_IN_CONTAINER=true` | No se escribe `docs/openapi.yaml` | — |

**Decisiones (Francisco):**
- 2026-12-14: la historia 0.5 se divide en tres specs (bff, contrato OpenAPI y panel), en la misma rama; esta es la segunda.
- 2026-12-20: la spec se mantiene entera aunque pasa de 1600 tokens.

</frozen-after-approval>

## Code Map

- `src/Holdpoint.Bff/Program.cs` -- registra `AddOpenApi` y, solo en `Development`, `MapOpenApi` con la ruta en YAML (`/openapi/v1.yaml`). La generación al compilar ejecuta `Program` hasta `Build()` sin variables de entorno: nada antes de `Build()` puede fallar por falta de `HP_*`, `POSTGRES_*` o de `/logs`.
- `src/Holdpoint.Bff/Controllers/AuthController.cs` -- añadir `[ProducesResponseType]` con `UserResponse` (200), `ProblemDetails` (400, 401) y 204, sin cambiar el comportamiento.
- `src/Holdpoint.Bff/Controllers/OpenApi/` -- los dos transformadores: el de enumerados (cualquier `enum` de `Holdpoint.Domain` pasa a `type: integer`, `enum` con los valores y `x-enum-varnames` con los nombres) y el de errores (`ProblemDetails` con `code` → `ErrorCode`, `codeDesc`, `reason` → `ConnectionFailureReason` y `reasonDesc`). El esquema de seguridad es `panelCookie` (cookie `hp_session`), en `me` y `logout`, no en `login`.
- `src/Holdpoint.Bff/Holdpoint.Bff.csproj` -- paquetes y generación al compilar en `docs/` (`OpenApiDocumentsDirectory`, nombre `openapi`), desactivada si `CI` o `DOTNET_RUNNING_IN_CONTAINER` valen `true`. Si la herramienta solo escribe JSON, se convierte a YAML en el mismo paso (riesgo «Por validar» de la arquitectura).
- `src/Holdpoint.Domain/Enums/` -- `Role`, `ErrorCode` y `ConnectionFailureReason`: fuente de los valores; no se cambian.
- `docs/openapi.yaml` -- pasa a ser el generado: solo los tres endpoints de acceso. `docs/openapi-objetivo.yaml` ya existe y conserva el objetivo; solo cambia `name: .Holdpoint.Auth` por `hp_session` en `panelCookie`.
- `.githooks/convenciones.py` (`pre_commit`, línea ~346) y `.githooks/pre-commit` -- añadir la comprobación del contrato junto a la de `main` y gitleaks.
- `tests/Holdpoint.Bff.Tests/BffFactory.cs` -- reutilizar para la prueba de contrato (entorno `Development`).
- `tests/smoke/lib/comun.sh` -- patrón de los humos; trabajar sobre una copia temporal del repositorio, nunca sobre el árbol real.
- `.github/workflows/ci.yml` -- ya ejecuta `dotnet test` y los humos: no hace falta cambiarlo.

## Tasks & Acceptance

**Execution:**
- [x] `src/Holdpoint.Bff/Holdpoint.Bff.csproj` -- paquetes y generación al compilar con sus condiciones.
- [x] `src/Holdpoint.Bff/Controllers/OpenApi/` y `Program.cs` -- transformadores, seguridad y endpoint en `Development`.
- [x] `src/Holdpoint.Bff/Controllers/AuthController.cs` -- tipos de respuesta.
- [x] `tests/Holdpoint.Bff.Tests/` -- prueba de contrato (AC-10b) y prueba del contenido (AC-10d).
- [x] `.githooks/convenciones.py` -- comprobación del contrato en `pre-commit`.
- [x] `tests/smoke/0-5-AC10a_compilar_escribe_openapi.sh` y `0-5-AC10c_hook_contrato_openapi.sh` -- humos sobre una copia temporal; la matriz del hook en el segundo.
- [x] `docs/openapi.yaml` -- regenerado con `HP_UPDATE_OPENAPI=1`; `docs/openapi-objetivo.yaml` con el nombre de la cookie.

**Acceptance Criteria:**
- AC-10a. Given `docs/openapi.yaml` con un contenido distinto del generado, when se compila el bff fuera de la CI y de un contenedor, then el fichero queda con el documento generado, en YAML y OpenAPI 3.1.
- AC-10b. Given el bff en memoria, when la prueba de contrato pide el documento y lo compara con `docs/openapi.yaml`, then falla si difieren, y con `HP_UPDATE_OPENAPI=1` reescribe el fichero y pasa.
- AC-10c. Given un commit con cambios preparados en `src/Holdpoint.Bff/` o `src/Holdpoint.Domain/` y `docs/openapi.yaml` modificado sin preparar, when se ejecuta el hook `pre-commit`, then rechaza el commit con «El contrato OpenAPI ha cambiado: revísalo y añádelo».
- AC-10d. Given el documento generado, when se lee, then describe `POST /api/auth/login`, `POST /api/auth/logout` y `GET /api/auth/me`; `roles` es una lista de `Role` con `type: integer` y `x-enum-varnames` iguales a los de `Domain`; los errores `400` y `401` son `application/problem+json` con `code` (`ErrorCode`, con `x-enum-varnames`) y `codeDesc`; y solo `me` y `logout` exigen `panelCookie`.

## Implementation Notes

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | blind, edge, gap | La tarea de conversión carga `Microsoft.OpenApi` de una ruta con la versión 2.13.0 escrita a mano | medium | patch | Es dependencia transitiva de `Microsoft.AspNetCore.OpenApi`: al subir ese paquete la ruta queda obsoleta o falta, y la CI no lo ve (`CI=true` desactiva la tarea) |
| 2 | blind | Cada controller tiene que hacerse visible con `[ApiExplorerSettings(IgnoreApi = false)]` | medium | patch | Un controller nuevo sin el atributo desaparece del contrato y la prueba sigue en verde, porque compara el documento generado consigo mismo |
| 3 | blind, edge | El esquema `ProblemDetails` no exige ningún campo y `status` admite `null`, entero o texto | medium | patch | `docs/openapi.yaml:131`; el objetivo exige `type`, `title`, `status`, `code` y `codeDesc`, y la fábrica siempre los envía |
| 4 | edge | `panelCookie` solo se exige con `[Authorize]`, aunque la política por defecto protege todo lo que no lleva `[AllowAnonymous]` | medium | patch | `PanelCookieTransformers.cs`: un endpoint protegido solo por la política por defecto saldría como anónimo |
| 5 | blind | El nombre `hp_session` está escrito dos veces (transformador y `Program.cs`) | low | patch | Si cambia uno, el contrato miente con las pruebas en verde; la corrección es una constante |
| 6 | blind, edge | `docs/openapi.yaml` no acaba en salto de línea, y `.editorconfig` pide `insert_final_newline` | low | patch | Guardarlo en el editor lo cambia y rompe AC-10b; los dos escritores (compilación y `HP_UPDATE_OPENAPI`) deben acabar en salto de línea y la comparación no depender de él |
| 7 | revisión propia | El hook añade «(git add docs/openapi.yaml)» al mensaje literal de la spec | low | patch | La spec pide el mensaje literal; la corrección es borrar el añadido |
| 8 | gap | Nada comprueba que `/openapi/v1.yaml` no exista fuera de `Development` | medium | patch (pruebas) | Verificado por la capa: ninguna prueba pide la ruta con `Production` |
| 9 | gap, blind | Nada comprueba que el fichero que escribe la compilación coincida con el que compara la prueba de contrato | medium | patch (pruebas) | El humo de AC-10a solo mira la forma del YAML; la CI no compila con la generación activa |
| 10 | blind, edge | AC-10d no comprueba el nombre de la cookie ni los campos obligatorios de `ProblemDetails` | low | patch (pruebas) | Respaldo de los hallazgos 3 y 5 |
| 11 | blind | La tarea de conversión puede no cargar en el MSBuild de .NET Framework (Visual Studio) | low | rechazado | El proyecto se compila con el SDK de .NET en WSL y en la CI; improbable |
| 12 | blind | La comprobación de `UserStore` depende de quedarse justo antes de `app.Run()` | low | rechazado | Está antes de `Run`, que es la última línea; improbable que alguien mapee después |
| 13 | blind | El documento no lleva descripción, `operationId` ni la versión 0.1.0 | low | rechazado | Cosmético; los clientes del panel se escriben a mano |
| 14 | blind, edge | El hook no detecta un contrato obsoleto si no se ha compilado | false | rechazado | Es el diseño de AD-20: el hook solo cubre el caso compilado y la garantía es la prueba de contrato en la CI |
| 15 | blind | El hook bloquea un commit parcial si `docs/openapi.yaml` tiene cambios sin preparar | false | rechazado | Ese fichero solo cambia al generarse: un cambio sin preparar es un contrato pendiente, que es lo que el hook debe parar |
| 16 | blind, edge | `EnumSchemaTransformer` pierde el `null` de un enumerado anulable y no admite tipos base distintos de `int` | low | rechazado | Ningún contrato usa hoy un enumerado anulable y todos los de `Domain` son `int` |
| 17 | blind | Los tres humos copian el mismo bloque de copia del repositorio | low | rechazado | Duplicación en pruebas; el arreglo es una refactorización |
| 18 | blind, edge | Las filas aceptadas del humo de AC-10c necesitan gitleaks | low | rechazado | El hook ya exige gitleaks y la CI lo instala (`0-2-AC6`) |
| 19 | edge | En un devcontainer (`DOTNET_RUNNING_IN_CONTAINER=true`) no se regenera el contrato | low | rechazado | El proyecto no usa devcontainer |
| 20 | edge | Si `OpenApiDocument.Load` no devuelve documento, la tarea falla con un `NullReferenceException` opaco | low | rechazado | Improbable: el JSON lo escribe la herramienta en el mismo paso |
| 21 | edge | El hook deja pasar el commit si falla la llamada a git o en un `--amend` sin cambios preparados | low | rechazado | Improbable; la prueba de contrato lo cubre |

## Design Notes

AC-10 de la historia se parte en cuatro (a a d) porque cada capa de AD-20 se prueba con una herramienta distinta. La compilación no escribe el fichero en la CI: si lo hiciera, la prueba de contrato compararía el documento consigo mismo y nunca fallaría; allí la garantía es la prueba. El nombre de la cookie del objetivo (`.Holdpoint.Auth`) se alinea con el del código (`hp_session`), que manda (AD-20). `docs/api.md` no se recorta hasta que el documento generado cubra sus endpoints.

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet build Holdpoint.sln && git diff --exit-code docs/openapi.yaml` -- expected: compila y el fichero no cambia.
- `PATH=~/.dotnet:$PATH dotnet test` -- expected: todo en verde, también las de integración.
- `for s in tests/smoke/*.sh; do PATH=~/.dotnet:$PATH bash "$s"; done` -- expected: todos con código 0, sin restos.
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».
