---
title: 'Historia 0.7: configuración de ejemplo de Claude Code'
type: 'chore'
created: '2026-12-20'
status: 'done'
baseline_commit: 'fdbb622bc5991bf37bf9b48bb5d61a5c2b1f2533'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/docs/validaciones/validacion-ad5-ad6.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Para poner Claude Code detrás de Holdpoint no hay ficheros de ejemplo: quien evalúa no sabe cómo apuntar el agente a la pasarela sin escribir el token, cómo impedir que use otros servidores MCP, ni qué instrucción necesita el modelo para declarar su objetivo (PRD §7.1, NFR-2, AD-6).

**Approach:** `deploy/claude-code/` con un `.mcp.json` hacia `http://localhost:8080/mcp` y el token por `${HP_AGENT_TOKEN}`, un `managed-settings.json` que solo permite el servidor de Holdpoint, el `CLAUDE.md` con la instrucción validada en la 0.1 y un `README.md` con las rutas del `managed-settings.json` en Linux y en Windows y los pasos para usarlos. Un humo por criterio en `tests/smoke/`. Historia 0.7, Issue #31.

## Boundaries & Constraints

**Always:** Ningún token ni secreto en los ficheros: solo `${HP_AGENT_TOKEN}`. El servidor se llama `holdpoint` y usa `"type": "http"`. El `managed-settings.json` restringe por URL (`allowedMcpServers` con `serverUrl`) y con `allowManagedMcpServersOnly: true`; rutas: `/etc/claude-code/managed-settings.json` (Linux y WSL) y `C:\Program Files\ClaudeCode\managed-settings.json` (Windows). La instrucción del `CLAUDE.md`, literal: «Al empezar una tarea, declara tu objetivo con `declare_goal` y pasa el identificador que devuelve en cada llamada». El `README.md` recoge lo aprendido en la 0.1: copiar los ficheros a una carpeta fuera de este repositorio y fuera de `/tmp/claude-*`, y comprobar con `/memory` que el `CLAUDE.md` se carga. Humos en bash, sin Docker, que la CI ya ejecuta.

**Never:** Ni `managed-mcp.json` ni más ajustes gestionados que los de MCP. Ningún cambio en la gateway, el bff ni el compose.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Token escrito | `.mcp.json` con un valor en lugar de `${HP_AGENT_TOKEN}` | El humo de AC-1 falla | — |
| Otro servidor | `.mcp.json` con un segundo servidor | El humo de AC-1 falla | — |
| JSON roto | `managed-settings.json` que no es JSON | El humo de AC-2 falla | — |
| Permite de más | `allowedMcpServers` con otra URL o sin `allowManagedMcpServersOnly` | El humo de AC-2 falla | — |
| Sin rutas | `README.md` sin la ruta de Linux o de Windows | El humo de AC-2 falla | — |

**Decisiones (Francisco):**
- 2026-12-20: el ejemplo se llama `deploy/claude-code/CLAUDE.md`, como dice AC-3. El `README.md` de esa carpeta avisa de que Claude Code lo carga al trabajar con ficheros de ella dentro de este repositorio, y de que por eso se usa copiado fuera.
- 2026-12-20: la spec se mantiene entera, en torno a 1600 tokens.

</frozen-after-approval>

## Code Map

- `docs/validaciones/validacion-ad5-ad6.md` (conclusión 2 y «Reproducir») -- lo aprendido: carpeta fuera del repositorio y de `/tmp/claude-*`, `/memory`.
- `docs/validaciones/ad5-ad6/agente/` -- `.mcp.json` y `CLAUDE.ejemplo.md` de la 0.1: patrón, no se reutilizan.
- `.env.example` -- `HP_AGENTS__0__NAME` y `HP_AGENTS__0__TOKEN`: el valor que se exporta como `HP_AGENT_TOKEN`.
- `README.md` (paso «5. Conectar Claude Code») -- hoy dice «tendrá»; pasa a enlazar `deploy/claude-code/README.md`.
- `tests/smoke/0-3-AC7_env_example_y_gitignore.sh` -- patrón de humo sin Docker (`raiz`, `FALLO:`, `OK AC-n`).
- `.github/workflows/ci.yml` -- ya ejecuta `tests/smoke/*.sh` en Linux; no cambia.

## Tasks & Acceptance

**Execution:**
- [x] `deploy/claude-code/.mcp.json` -- servidor `holdpoint`, HTTP, cabecera con `${HP_AGENT_TOKEN}`.
- [x] `deploy/claude-code/managed-settings.json` -- `allowManagedMcpServersOnly` y `allowedMcpServers` con la URL de la pasarela.
- [x] `deploy/claude-code/CLAUDE.md` -- la instrucción literal.
- [x] `deploy/claude-code/README.md` y `README.md` -- rutas en Linux y Windows, cómo usar los ficheros y cómo comprobar que se carga el `CLAUDE.md`.
- [x] `tests/smoke/0-7-AC{1,2,3}_*.sh` -- un humo por criterio, que también rechaza las filas de la matriz (con `jq` o `python3`).

**Acceptance Criteria:**
- AC-1. Given `deploy/claude-code/.mcp.json`, when el humo lo lee, then es JSON válido con un único servidor, que apunta a `http://localhost:8080/mcp` con `"type": "http"`, y la cabecera es `Bearer ${HP_AGENT_TOKEN}`, sin ningún token escrito.
- AC-2. Given `deploy/claude-code/managed-settings.json`, when el humo lo valida, then es JSON válido, solo permite el servidor MCP de Holdpoint, y `deploy/claude-code/README.md` da su ruta en Linux y en Windows.
- AC-3. Given `deploy/claude-code/CLAUDE.md`, when el humo lo lee, then contiene la instrucción «Al empezar una tarea, declara tu objetivo con `declare_goal` y pasa el identificador que devuelve en cada llamada».

## Implementation Notes

- Formato y rutas de `managed-settings.json` tomados de la documentación oficial de Claude Code (code.claude.com, `managed-mcp` y `managed-settings`) el 2026-12-20. Los humos validan estructura y texto; que Claude Code aplique el fichero es una comprobación manual, con los pasos del `README.md`.
- Los humos se escribieron antes que los ficheros y fallaron por «no existe», en los dos modos.
- Cambios de pruebas tras la revisión, aprobados por Francisco el 2026-12-20: cada humo ejecuta siempre su autoprueba (la CI no pasaba `--autoprueba`), y AC-1 exige el nombre `holdpoint` y una lista cerrada de claves.

## Spec Change Log

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | gap, blind | La CI ejecuta los humos sin `--autoprueba`: las filas de la matriz nunca se comprueban solas | medium | patch (pruebas) | `ci.yml` lanza `bash "$s"`; `autoprueba` solo aparece en los propios scripts |
| 2 | gap, blind, edge | AC-1 no comprueba el nombre `holdpoint`, y un token corto en otra cabecera o clave pasaría | low | patch (pruebas) | El humo toma `to_entries[0]` y su filtro de token es `prueba-\|[A-Za-z0-9]{32,}` |
| 3 | blind, edge | El `README.md` no avisa de que `managed-settings.json` se aplica a toda la máquina ni de cómo quitarlo | medium | patch | Con `allowManagedMcpServersOnly` bloquea todo otro servidor MCP, también en las sesiones de desarrollo |
| 4 | blind, edge | Los pasos no comprueban que el agente llega a la pasarela: aprobación del `.mcp.json`, `/mcp` y falta de `HP_AGENT_TOKEN` | low | patch | Solo se comprobaba `/memory` |
| 5 | blind, edge | La URL debe coincidir exactamente en `.mcp.json` y `managed-settings.json` | low | patch | La 0.1 usó `127.0.0.1`; con otra forma la lista bloquea la pasarela |
| 6 | blind | `deploy/claude-code/CLAUDE.md` puede cargarse en las sesiones de desarrollo de este repositorio | low | defer | Decisión de Francisco (AC-3); excluirlo toca el arnés |
| 7 | blind, edge | Falta la ruta de macOS | low | rechazado | SM-4 y AC-2 piden Linux y Windows |
| 8 | blind, edge | Sin `jq`, los humos dan un mensaje engañoso | low | rechazado | La CI de Linux lo trae; el arreglo añade una guarda |
| 9 | edge | La copia «token escrito» no ejercita el filtro de tokens | low | rechazado | Queda cubierto por la lista cerrada de claves del hallazgo 2 |
| 10 | secrets | Sin hallazgos | — | — | `Bearer prueba-agente-1` del humo es inventado y solo aparece en una copia que debe fallar |

## Design Notes

Para que las filas de la matriz pasen por rojo, cada humo separa la comprobación en una función que recibe la ruta del fichero; el humo la aplica al fichero real y, en un modo de autocomprobación (`--autoprueba`), a copias temporales rotas, y falla si alguna se acepta.

## Verification

**Commands:**
- `for s in tests/smoke/0-7-*.sh; do bash "$s"; done` -- expected: código 0 y `OK AC-n` en cada uno.
- `for s in tests/smoke/0-7-*.sh; do bash "$s" --autoprueba; done` -- expected: código 0 (todas las copias rotas se rechazan).
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».
