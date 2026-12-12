---
title: 'Validar los supuestos de AD-5 y AD-6 con Claude Code'
type: 'chore'
created: '2026-12-12'
status: 'done'
route: 'oneshot'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/poc/README.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** AD-5 (espera con la llamada abierta y progreso) y AD-6 (sesión con `holdpoint_session` y transporte sin estado) se apoyan en dos supuestos que la prueba de concepto solo vio en parte: que el modelo pasa el identificador de sesión en cada llamada y que Claude Code mantiene viva una llamada larga con progreso, cancela de forma detectable y pasa a segundo plano sin cortarla. Si fallan, la épica 3 se construiría sobre arena.

**Approach:** Comprobación manual con informe, fuera del ciclo TDD (historia 0.1, #15; ticket #16): un servidor MCP de prueba sin estado, derivado de `poc/pasarela`, que registra cada petición; un proyecto de agente con el `CLAUDE.md` de la arquitectura; sesiones reales de Claude Code; y el informe `docs/validaciones/validacion-ad5-ad6.md`, que concluye «se mantiene» o «se aplica la contingencia» para cada supuesto.

## Boundaries & Constraints

**Always:** Claude Code real (2.1.346 o la instalada), sin `MCP_TOOL_TIMEOUT` definido (comprobado en el entorno y en los `settings.json`). Revisión de protocolo 2026-07-28 y `HttpServerSessionMode.Stateless`. Cada observación del informe lleva fecha, versión de Claude Code, modelo y la traza del servidor que la respalda. Una contingencia se anota y se lleva a Francisco; no se aplica aquí.

**Never:** tocar la arquitectura, `src/`, la solución ni `poc/pasarela`; reenviar a un servidor real (el de prueba contiene sus propias herramientas); definir `MCP_TOOL_TIMEOUT`; tokens reales en el repositorio.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Sesión pasada | Tarea de ≥ 10 llamadas tras `declare_goal` | Traza con el `holdpoint_session` de cada llamada y si coincide con el emitido | Llamada sin él o con otro: se cuenta como fallo del supuesto |
| Espera larga | `esperar_aprobacion` (300 s, progreso cada 10 s) | Traza con `progressToken` y resultado pasados 60 s | Sin token o corte: se anota el instante |
| Cancelación | Esc durante la espera | Traza de `notifications/cancelled`, petición abortada o nada | «Nada» también es un resultado |
| Segundo plano | Espera > 120 s | Qué muestra Claude Code y si la petición sigue abierta en la traza | — |

**Decisiones (Francisco, 2026-12-12):**
- Claude Code lo maneja el agente con `tmux` (prompts, Esc para cancelar, capturas de pantalla); Francisco revisa el informe.
- AC-1 se hace con Haiku y con Sonnet; AC-2 a AC-4, que dependen del cliente y no del modelo, solo con Haiku.
- El servidor de prueba y el proyecto del agente viven en `docs/validaciones/ad5-ad6/`, junto al informe, como evidencia reproducible.
- Ruta `oneshot`: no hay código de producción ni pruebas automáticas (excepción de la convención «Pruebas»).

</frozen-after-approval>

## Code Map

- `poc/pasarela/Program.cs` -- base: `HttpClient` sin límite, `Params.ProgressToken`, `NotifyProgressAsync(token, new ProgressNotificationValue{...})`, captura de `OperationCanceledException` y registro de `ClientCapabilities`. Se copia y adapta; no se modifica.
- `poc/pasarela/Pasarela.csproj` -- `net10.0` y `ModelContextProtocol.AspNetCore` 2.4.0; mismo paquete.
- `poc/README.md` -- resultados previos (2.1.331, Haiku): token en `_meta`, el progreso reinicia el límite, segundo plano a los 120 s. El informe los cita y compara.
- `_bmad-output/planning-artifacts/architecture/.../ARCHITECTURE-SPINE.md` -- AD-5, AD-6, Deferred (contingencias) y Despliegue «Claude Code» (texto literal de la instrucción del `CLAUDE.md`).
- SDK: `HttpServerTransportOptions.SessionMode = HttpServerSessionMode.Stateless` (existe en 2.4.0). `~/.dotnet/dotnet` (10.0.404), fuera del PATH.

## Tasks & Acceptance

**Execution:**
- [x] `docs/validaciones/ad5-ad6/servidor/` -- servidor MCP sin estado en `127.0.0.1:5300`: `declare_goal` (devuelve un UUID), `listar_tareas`, `crear_tarea`, `editar_tarea` y `esperar_aprobacion` (300 s, progreso cada 10 s con mensaje en español); añade `holdpoint_session` (opcional, string) al esquema de todas salvo `declare_goal`; escribe una línea JSON por evento en `trazas.jsonl` (hora, método, herramienta, `holdpoint_session`, si coincide, `progressToken`, cancelación, duración) -- es la evidencia de cada criterio.
- [x] `docs/validaciones/ad5-ad6/agente/` -- `.mcp.json` hacia el servidor de prueba y `CLAUDE.md` con la instrucción literal de la arquitectura -- entorno del agente.
- [x] Sesiones de Claude Code -- con `tmux`: AC-1 con Haiku y con Sonnet (≥ 10 llamadas cada uno); AC-2 a AC-4 con Haiku.
- [x] `docs/validaciones/validacion-ad5-ad6.md` -- informe: entorno, resultados por criterio con trazas, comparación con la prueba de concepto y conclusión por supuesto.

**Acceptance Criteria:** los AC-1 a AC-5 de la historia 0.1 en `epics.md`, sin cambios.

## Implementation Notes

- Servidor: herramientas con `WithListToolsHandler` y `WithCallToolHandler` (esquema a mano, con `holdpoint_session`) y un middleware que registra cada petición HTTP (método JSON-RPC, `abortada`, duración). Así se ve también lo que no pasa por el manejador. Una traza por prueba (`--Prueba=<nombre>`) en `servidor/trazas/`.
- Entorno del agente: Claude Code se lanza con `env -i`, porque la sesión anidada heredaba las variables `CLAUDE_CODE_*`, desde una copia del agente fuera del repositorio (`~/holdpoint-validacion-agente`, borrada al terminar). Dentro del repo carga también el `CLAUDE.md` raíz. Bajo `/tmp/claude-1000/` Claude Code no carga el `CLAUDE.md` (comprobado con `claude -p`).
- Sorpresa: la primera pasada de AC-1 se hizo sin el `CLAUDE.md` cargado, y Haiku no pasó el identificador en ninguna de las 10 llamadas. Se conserva como contraprueba (`descartada-ac1-haiku-sin-claude-md.jsonl`) y se repitió con el `CLAUDE.md` cargado.
- Resultados: AC-1 10/10 (Haiku y Sonnet); AC-2 resultado a los 300 s con 29 progresos; AC-3 petición abortada sin `notifications/cancelled`; AC-4 segundo plano a los 120 s con la petición viva hasta los 300 s. AD-5 y AD-6 se mantienen.
- La ruta del directorio personal se sustituye por `~/` en las trazas, porque el repositorio es público.
- Se corrige la espera con `IntervaloProgreso=0`, que habría girado sin pausa.

## Verification

**Commands:**
- `~/.dotnet/dotnet build docs/validaciones/ad5-ad6/servidor` -- expected: compila sin errores.

**Manual checks (if no CLI):**
- El informe tiene una observación con traza para cada AC-1 a AC-4 y una conclusión por supuesto (AC-5).

## Review Triage Log

Revisiones activas: Blind Hunter y Secrets Hunter. No se omite ninguna capa.

- Secrets Hunter: sin hallazgos. Las rutas personales ya estaban sustituidas por `~/`, y los argumentos sin ocultar son aceptables en un servidor de validación sin datos sensibles.
- `medium` (patch): el informe decía que la extensión de Tasks no aparecía, pero está en las sesiones interactivas y no en `claude -p`; comprobado con `grep` en las trazas. Se corrige la tabla y se añade la consecuencia 3.
- `medium` (patch): sin evidencia en el repositorio para lo que el servidor no ve (el modelo, el paso a segundo plano, la interfaz al cancelar). Se añade `ad5-ad6/capturas.md`, con el texto literal de `tmux capture-pane`.
- `medium` (patch): faltaban los prompts literales; ahora están en `capturas.md`.
- `medium` (patch): el `CLAUDE.md` anidado se cargaría en las sesiones de Holdpoint que lean esa carpeta. Se renombra a `CLAUDE.ejemplo.md`, y el informe explica cómo copiarlo.
- `medium` (patch): no se decía el alcance de la conclusión de AD-6 (un turno, sin `/compact`, sin cambio de objetivo, sin subagentes). Se añade «Lo que no se probó».
- `low` (patch): la traza descartada estaba renombrada y tenía eventos sin explicar. El informe ya explica el renombrado, la prueba con `curl` y el intento cerrado.
- `low` (patch): las trazas se acumulan con el mismo `--Prueba`; se avisa en «Cómo reproducirlo».
- `low` (patch): no se explicaba la causa de `/tmp/claude-*` ni cómo comprobar la carga. Se añade una hipótesis y la comprobación con `/memory` y el panel.
- `low` (patch): los nombres de las herramientas en español chocan con la regla de la arquitectura. Lo pedía la spec; se anota en el informe.
- `false`: los ficheros de seguimiento iban por detrás, pero los actualiza el propio paso de cierre (spec `done`, historia en `review`). El Issue y el tablero se actualizan después del commit.
- `low` (rechazado): la carpeta de trazas se busca con una ruta relativa desde `bin/Debug/net10.0`. «Cómo reproducirlo» usa esa ruta; arreglarlo no compensa en un servidor de validación.
