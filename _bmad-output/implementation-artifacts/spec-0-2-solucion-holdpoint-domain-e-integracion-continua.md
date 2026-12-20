---
title: 'Solución, Holdpoint.Domain e integración continua'
type: 'feature'
created: '2026-12-13'
status: 'done'
route: 'dispatch'
review_loop_iteration: 0
baseline_commit: '858e0a8a816c455625809d7c99b006d3b91f171c'
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/docs/modelo-datos.md'
  - '{project-root}/docs/api.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Todavía no hay solución .NET, ni una definición única de los enumerados (AD-9), ni una CI que compile, pruebe y busque secretos en el historial (AD-24, capa 3). Todas las historias siguientes dependen de esa base.

**Approach:** `Holdpoint.sln` con `Holdpoint.Domain` (solo los enumerados) y `Holdpoint.Domain.Tests` (xUnit v3 sobre Microsoft Testing Platform); un `enums.ts` generado para el panel; y un workflow de GitHub Actions que compila y prueba en Linux y Windows, y que en Linux ejecuta los scripts de humo y gitleaks sobre todo el historial. Historia 0.2, Issue #17, ticket #18.

## Boundaries & Constraints

**Always:** SDK 10.0.404 fijado en `global.json`, con `"test": { "runner": "Microsoft.Testing.Platform" }`. Versiones del Stack de la arquitectura: `xunit.v3` 4.0.3 y gitleaks 8.30.1. Los enumerados siguen al pie de la letra las tablas de `docs/modelo-datos.md#enumerados` y `docs/api.md#códigos-de-error`: mismos nombres y valor explícito en cada miembro. Código en inglés y comentarios en español. Las pruebas que leen ficheros localizan la raíz del repositorio buscando `Holdpoint.sln` hacia arriba, e ignoran las diferencias de fin de línea (CI en Windows).

**Never:** reglas de AD-9 que no piden estos criterios (clasificación, política propuesta, transiciones, ocultación, textos de error): llegan con sus historias. Tampoco se crean proyectos de `src/` distintos de `Holdpoint.Domain`, ni el panel (más allá de `src/panel/src/domain/enums.ts`), ni compose, ni trabajos de CI de historias posteriores (integración, E2E, Vitest…). Ningún secreto literal, ni siquiera en las pruebas: el token falso de AC-6 se genera al ejecutarse. `.gitleaks.toml` no gana exclusiones.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| `enums.ts` al día | Fichero igual al generado | La prueba AC-3 pasa | — |
| `enums.ts` desfasado | Un enumerado cambia o el fichero falta | AC-3 falla con un mensaje que indica `HP_UPDATE_ENUMS=1` | Con `HP_UPDATE_ENUMS=1`, se reescribe y la prueba pasa |
| Secreto en el historial | Commit con un token con forma real | gitleaks falla (código ≠ 0) | La CI falla |
| Valor de prueba | `HP_AGENT_TOKEN=prueba-token-agente-dev` | gitleaks no lo marca | — |

**Decisiones (Francisco, 2026-12-13):**
- Al acabar, la rama `task/17-…` se sube a `origin` para ver la CI real en Linux y Windows (`gh run watch`). El resultado se anota en Implementation Notes, y la rama remota se borra al cerrar la historia.
- La spec se mantiene entera, aunque pasa de 1600 tokens: es un único objetivo, la base de la que dependen las historias siguientes.

</frozen-after-approval>

## Code Map

- `.gitleaks.toml` -- ya existe y cumple AC-6: amplía las reglas por defecto y excluye el patrón `^prueba-[a-z0-9-]+$` y el manifiesto generado de BMAD (un fichero generado, que AD-24 permite). No se toca.
- `.githooks/convenciones.py` -- el hook `pre-commit` ya pasa gitleaks por lo preparado para el commit. Reutilizarlo como referencia de la invocación (`gitleaks git --redact`).
- `.editorconfig` -- 4 espacios en `*.cs` y `*.csproj` y LF. Los ficheros nuevos lo siguen.
- `ARCHITECTURE-SPINE.md` (Repositorio, Stack, convención «Pruebas») -- estructura `src/` y `tests/`, versiones, `Category=Integration` excluido en Windows.
- El historial actual pasa gitleaks (95 commits, sin fugas, comprobado el 2026-12-13). `~/.dotnet/dotnet` (10.0.404) no está en el PATH: en local, usa `PATH=~/.dotnet:$PATH`.

## Tasks & Acceptance

**Execution:**
- [x] `global.json`, `Holdpoint.sln` (formato `.sln`, no `.slnx`), `Directory.Build.props` (`net10.0`, `Nullable`, `ImplicitUsings`) -- base de la solución.
- [x] `src/Holdpoint.Domain/` -- biblioteca sin dependencias; un fichero por enumerado en `Enums/`, en el espacio de nombres `Holdpoint.Domain`: los 12 de `modelo-datos.md`, más `ErrorCode` y `ConnectionFailureReason`.
- [x] `tests/Holdpoint.Domain.Tests/` -- xUnit v3 sobre MTP; las pruebas de AC-2 a AC-4.
- [x] `src/panel/src/domain/enums.ts` -- generado con `HP_UPDATE_ENUMS=1`, nunca a mano.
- [x] `.github/workflows/ci.yml` -- en cada push y en cada pull request: trabajo `build-test` con matriz `ubuntu-latest` y `windows-latest` (`setup-dotnet` con `global-json-file`, compilar, probar y excluir `Category=Integration`); trabajo `linux` (solo Ubuntu) con `fetch-depth: 0`, gitleaks 8.30.1 descargado de su release oficial, los scripts de `tests/smoke/` y `gitleaks git --redact` sobre todo el historial.
- [x] `tests/smoke/` -- un script de bash por criterio de infraestructura (AC-1, AC-5 y AC-6), con `set -euo pipefail`.

**Acceptance Criteria:**
- AC-1. Given un clon limpio, when se ejecutan `dotnet build Holdpoint.sln` y `dotnet test` con el SDK de `global.json` (10.0.404), then compila sin errores y las pruebas se ejecutan con Microsoft Testing Platform y xUnit v3.
- AC-2. Given `Holdpoint.Domain`, when se ejecutan sus pruebas, then cada enumerado de `docs/modelo-datos.md` y de `docs/api.md` (`ErrorCode`, `ConnectionFailureReason`) existe con cada nombre y número de su tabla, leídos de los propios documentos.
- AC-3. Given los enumerados de `Holdpoint.Domain`, when `src/panel/src/domain/enums.ts` no coincide con lo que se genera por reflexión, then la prueba falla, y con `HP_UPDATE_ENUMS=1` lo reescribe.
- AC-4. Given el ensamblado `Holdpoint.Domain`, when una prueba recorre sus referencias, then ninguna empieza por `Microsoft.AspNetCore`, `Npgsql`, `Dapper`, `StackExchange.Redis` ni `ModelContextProtocol`.
- AC-5. Given `.github/workflows/ci.yml`, when se inspecciona, then se ejecuta en push, compila y prueba en `ubuntu-latest` y `windows-latest`, y ningún paso de prueba ignora los fallos.
- AC-6. Given gitleaks con `.gitleaks.toml`, when recorre un repositorio temporal con un token generado con forma real, then falla; con solo `prueba-token-agente-dev`, pasa; y el workflow ejecuta gitleaks sobre todo el historial (`fetch-depth: 0`).

## Design Notes

Formato de `enums.ts`: objetos `as const` (sin `enum` de TypeScript), en el orden de declaración y con una cabecera que diga que el fichero se genera y no se edita.

```ts
// Generado desde Holdpoint.Domain (AD-9). No editar: HP_UPDATE_ENUMS=1 dotnet test
export const Classification = { ReadOnly: 1, Normal: 2, Destructive: 3, Unannotated: 4 } as const;
export type Classification = (typeof Classification)[keyof typeof Classification];
```

Nombres de los scripts de humo: `tests/smoke/0-2-AC1_compila_y_prueba.sh`, `0-2-AC5_workflow_linux_y_windows.sh` y `0-2-AC6_gitleaks_historial.sh`.

## Implementation Notes

- TDD en tres fases: un subagente escribió las pruebas (rojas por la razón esperada), otro implementó sin tocarlas (hash SHA-256 comprobado) y la suite completa quedó en verde: 3 pruebas xUnit, los tres scripts de humo y gitleaks sobre el historial sin fugas.
- Los enumerados se generaron a partir de las tablas de los documentos, y `enums.ts` con `HP_UPDATE_ENUMS=1 dotnet test`.
- Tras la revisión, el autor de las pruebas endureció AC-2 y AC-6 (ver el registro de abajo); los hashes de las pruebas se volvieron a tomar después de su cambio.
- CI real en GitHub (ejecución 49128430149, commit 66a2e8b): los tres trabajos en verde. «Compilar y probar» en `ubuntu-latest` y `windows-latest` con 3/3 pruebas; «Humo y secretos (Linux)» con `OK AC-1`, `OK AC-5`, `OK AC-6` y gitleaks 8.30.1 sin fugas en todo el historial. Única anotación: `actions/checkout@v4` y `actions/setup-dotnet@v4` usan Node.js 20, ya obsoleto, y GitHub los fuerza a Node.js 24; no falla nada.
- A petición de Francisco, se actualizan a `actions/checkout@v7` y `actions/setup-dotnet@v6` (Node.js 24). Ejecución 49129125390 (commit ff708af): los tres trabajos en verde y sin anotaciones.

- 2026-12-20 (Francisco, al abrir la PR de la épica 0): la CI deja de duplicarse. En cada push, `build-test`, `panel` y `secretos` (gitleaks sobre todo el historial, AD-24); los humos, en su propio workflow `humo.yml` (trabajo «Humo (Linux)»), solo en las pull requests hacia `main`, sobre el commit de merge, para corregir un fallo antes de integrar y no después. «Humo (Linux)» es un check requerido en la protección de `main`; va en un fichero aparte para que el push no deje un gemelo saltado que lo dé por bueno. El humo 0-3-AC8 se adapta (autor de pruebas, aprobado por Francisco).

## Review Triage Log

Capas: Blind Hunter, Edge Case Hunter, Verification Gap y Secrets Hunter. No se omite ninguna.

- Secrets Hunter: sin hallazgos. El token `ghp_` se genera al ejecutar en un repositorio temporal y la salida va con `--redact`.
- `medium` (patch): AC-2 no comparaba conjuntos; un enumerado nuevo en `## Enumerados` o un enum público extra en `Holdpoint.Domain` pasaban sin aviso (el extra acabaría en `enums.ts`). El autor de las pruebas añade las dos comparaciones.
- `medium` (patch): el caso negativo de AC-6 aceptaba cualquier salida distinta de 0, también un `.gitleaks.toml` roto. Ahora exige `--exit-code 42`.
- `medium` (patch): `prueba-token-agente-dev` no lo marcan ni las reglas por defecto (comprobado por el revisor), así que nada probaba la allowlist `^prueba-`. Se añade un valor `prueba-` aleatorio de alta entropía que pasa, y el mismo sin prefijo, que falla.
- `low` (patch): la generación del token con `head -c 36` podía dar SIGPIPE con `pipefail`; corrección directa con `od` y aritmética de bash.
- `medium` (patch): `ci.yml` excluía `Category=Integration` también en Ubuntu, contra la convención «Pruebas» (solo Windows la excluye). Ahora el filtro solo se aplica en Windows.
- `low` (rechazado): `ReadTable` no se para en el siguiente encabezado y una fila corta lanzaría `IndexOutOfRange`; los documentos actuales están bien y el arreglo añade guardas.
- `low` (rechazado): descarga de gitleaks sin verificar la suma de comprobación y acciones fijadas por etiqueta; poco probable y añade pasos.
- `false`: CI duplicada en push y pull request; la spec pide ambos disparadores.
- `false`: el trabajo `linux` ejecuta `dotnet test` sin filtro desde AC-1; en Linux sí deben correr las de integración.
- `low` (rechazado): AC-5 comprueba el workflow con grep y no analiza el YAML; la ejecución real en GitHub lo confirma.
- `false`: estado `in-review` frente a `in-progress` en sprint-status; es el flujo normal, y la CI real se anota al subir la rama.
- `low` (rechazado): enumerados en `int` y no en `short` frente al `smallint` de la base de datos; Dapper convierte sin problema y ninguna regla lo pide.
- `low` (rechazado): sin política de avisos como errores en `Directory.Build.props`; ningún criterio lo pide.
- `low` (rechazado): enums internos o anidados, o con base mayor que `int`, en la generación; no existen ni es probable.
- `low` (rechazado): AC-4 no ve un paquete prohibido sin uso en el IL; el criterio pide recorrer las referencias del ensamblado, y un paquete sin uso no llega al ejecutable.
- `low` (rechazado): AC-1 copia el árbol de trabajo y no `HEAD`; en CI el árbol es un clon limpio.

## Verification

**Commands:**
- `PATH=~/.dotnet:$PATH dotnet build Holdpoint.sln && PATH=~/.dotnet:$PATH dotnet test` -- expected: sin errores y todas las pruebas en verde.
- `for s in tests/smoke/0-2-*.sh; do PATH=~/.dotnet:$PATH bash "$s"; done` -- expected: los tres terminan con código 0.
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».
