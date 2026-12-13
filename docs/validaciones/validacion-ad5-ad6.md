# Validación de los supuestos de AD-5 y AD-6 con Claude Code

Historia 0.1 de la épica 0 (Issue #15, ticket #16). Comprobación manual con informe, fuera del ciclo TDD. Se hizo el 12 de diciembre de 2026.

| Supuesto | Arquitectura | Conclusión |
| --- | --- | --- |
| El modelo pasa `holdpoint_session` en cada llamada | AD-6 | **Se mantiene**, con la instrucción del `CLAUDE.md` del agente |
| El progreso MCP evita el límite de 60 s, la cancelación se detecta y el paso a segundo plano no corta la llamada | AD-5 | **Se mantiene** |

No hay que aplicar ninguna contingencia, así que no hay nada que llevar a Francisco antes de la épica 3. Hay algunas notas para la gateway y para la historia 0.7 en [Consecuencias](#consecuencias-para-las-épicas-siguientes).

## Entorno

| Elemento | Valor |
| --- | --- |
| Claude Code | 2.1.346, en sesión interactiva con `tmux` (AC-1, AC-3 y AC-4) y en `claude -p` (AC-2) |
| Modelos | Haiku 5.5 (`claude-haiku-5-5`) en AC-1 a AC-4, y Sonnet 5.5 en AC-1 |
| `MCP_TOOL_TIMEOUT` | Sin definir: no aparece en el entorno ni en los `settings.json`, y Claude Code se lanzó con `env -i` |
| Protocolo | Revisión `2026-07-28`. Claude Code empieza con `server/discover` y no envía `initialize` |
| Servidor | [`ad5-ad6/servidor/`](ad5-ad6/servidor/), con .NET 10.0.404 y `ModelContextProtocol.AspNetCore` 2.4.0, en `HttpServerSessionMode.Stateless` y escuchando en `127.0.0.1:5300` |
| Agente | [`ad5-ad6/agente/`](ad5-ad6/agente/): un `.mcp.json` hacia el servidor y `CLAUDE.ejemplo.md`, con la instrucción literal de la arquitectura (Despliegue, «Claude Code»), que se copia como `CLAUDE.md` al reproducir. Se llama así para que no se cargue en las sesiones de Claude Code de este repositorio |

El servidor ofrece `declare_goal`, `listar_tareas`, `crear_tarea`, `editar_tarea` y `esperar_aprobacion`. Esta última espera 300 s y envía progreso cada 10 s con el mensaje «Pendiente de aprobación; quedan m:ss». Todas las herramientas salvo `declare_goal` tienen `holdpoint_session` en el esquema. El servidor escribe una línea JSON por evento en [`servidor/trazas/`](ad5-ad6/servidor/trazas/), un fichero por prueba. Cada petición HTTP queda registrada con su método JSON-RPC, su duración y si el cliente la abortó, así que también se ve lo que no llega al manejador de herramientas, como `notifications/cancelled`. En las trazas, la ruta del directorio personal aparece como `~/`. Lo que el servidor no puede ver (el modelo de cada sesión, lo que muestra la interfaz y el paso a segundo plano) está en [`ad5-ad6/capturas.md`](ad5-ad6/capturas.md), junto con los prompts literales.

Los nombres de las herramientas están en español, como pide la spec de la historia. El servidor de ejemplo de la historia 0.4 los tendrá en inglés, como manda la arquitectura, pero eso no cambia lo que aquí se mide.

## Resultados

### AC-1. Paso de `holdpoint_session`

La misma tarea para los dos modelos: listar, renombrar el duplicado, crear cinco tareas una a una, renombrar otras dos y volver a listar. El prompt no menciona la sesión.

| Modelo | Llamadas tras `declare_goal` | Con el identificador emitido | Traza |
| --- | --- | --- | --- |
| Haiku 5.5 | 10 | **10 de 10** | [`ac1-haiku.jsonl`](ad5-ad6/servidor/trazas/ac1-haiku.jsonl) |
| Sonnet 5.5 | 10 | **10 de 10** | [`ac1-sonnet.jsonl`](ad5-ad6/servidor/trazas/ac1-sonnet.jsonl) |

Los dos modelos llaman primero a `declare_goal` (23:42:16 y 23:43:42) y repiten su identificador en todas las llamadas siguientes. En AC-2, AC-3 y AC-4, Haiku también declaró el objetivo y pasó el identificador.

**Contraprueba no planificada.** En la primera pasada, Claude Code no cargó el `CLAUDE.md`, porque el proyecto del agente estaba en `/tmp/claude-1000/…`. Haiku no llamó a `declare_goal`, y ninguna de las 10 llamadas llevó el identificador ([`descartada-ac1-haiku-sin-claude-md.jsonl`](ad5-ad6/servidor/trazas/descartada-ac1-haiku-sin-claude-md.jsonl)). Esa traza se grabó como `ac1-haiku` y luego se renombró, así que su primera línea aún dice `ac1-haiku`. El `POST` sin método que respondió 400 a las 23:37:36 es una prueba de vida del servidor hecha con `curl`. El segundo `server/discover` y el segundo `tools/list` son de un intento con el entorno limpio que se cerró antes de enviar el prompt. El esquema solo no basta: el supuesto depende de que la instrucción llegue al modelo.

### AC-2. Progreso y límite de 60 s

`claude -p` con Haiku pide aprobación con `esperar_aprobacion` ([`ac2-haiku.jsonl`](ad5-ad6/servidor/trazas/ac2-haiku.jsonl)).

- Claude Code envía `progressToken` en cada `tools/call`, dentro de `_meta` (`"progressToken":2`), junto con `io.modelcontextprotocol/protocolVersion`, `clientInfo` y `clientCapabilities`.
- La llamada **llega a su resultado a los 300 s**: 29 notificaciones de progreso, `http_fin` con `abortada: false` y estado 200. El agente recibe «Aprobada: …». El comando tarda 307,8 s en total.

### AC-3. Cancelación

En una sesión interactiva con Haiku se pulsa Esc a los 34 s de espera, a las 23:51:25.478 ([`ac3-haiku.jsonl`](ad5-ad6/servidor/trazas/ac3-haiku.jsonl)).

- **Llega la petición abortada**: a las 23:51:25.543 el `CancellationToken` del manejador se dispara (`cancelada_en_manejador`, 33,9 s), y la petición HTTP termina con `abortada: true`.
- **No llega `notifications/cancelled`**: la traza no tiene ninguna petición con ese método, ni durante la prueba ni después.
- Claude Code muestra «Interrupted · What should Claude do instead?» y «no result recorded for 1 other call».

### AC-4. Paso a segundo plano

En una sesión interactiva con Haiku, la misma espera de 300 s ([`ac4-haiku.jsonl`](ad5-ad6/servidor/trazas/ac4-haiku.jsonl)).

- Durante la espera, la interfaz muestra «Calling validacion · 30s…» y, debajo, el mensaje del progreso: «Pendiente de aprobación; quedan 4:30».
- **A los 120 s la llamada pasa a segundo plano.** El modelo recibe: «MCP tool "validacion/esperar_aprobacion" is still running after 120s. It was moved to the background as task kjoihcelc and keeps running; you'll receive a notification with the result when it completes. […] Note: it does not survive exiting this session». El agente cierra su turno, avisa de que la petición sigue en segundo plano y no ejecuta nada.
- **La petición sigue abierta**: el progreso continúa después de los 120 s (n.º 14 a los 140 s, y así hasta el n.º 29 a los 290 s). La espera termina a los 300 s con `abortada: false`.
- Al terminar, Claude Code avisa con «MCP task kjoihcelc (validacion/esperar_aprobacion) completed», y el agente retoma la tarea con el resultado.

### Prueba adicional: umbral del segundo plano y cierre de la sesión

Se hizo el 13 de diciembre, con el mismo entorno y Haiku, para ver si los 120 s se pueden cambiar ([`extra-auto-background-30s.jsonl`](ad5-ad6/servidor/trazas/extra-auto-background-30s.jsonl)).

- **El umbral se puede cambiar.** Con `CLAUDE_CODE_MCP_AUTO_BACKGROUND_MS=30000` en el entorno de Claude Code, el aviso dice «is still running after 30s. It was moved to the background as task kl8m0w3n8…». La petición sigue abierta después: el progreso llega hasta el n.º 5, a los 50 s. Esta variable no está documentada; su nombre se sacó del binario de la 2.1.346, y podría cambiar en otra versión. En el mismo binario aparecen también `CLAUDE_CODE_DISABLE_MCP_TASK_BACKGROUND` y `CLAUDE_CODE_MCP_TOOL_IDLE_TIMEOUT`, que no se probaron.
- **Al cerrar Claude Code, la petición se aborta.** Se cerró con la tarea en segundo plano a las 13:29:56.405. A las 13:29:56.421 el manejador recibe la cancelación, y la petición termina con `abortada: true` a los 60,8 s. No llega `notifications/cancelled`: es lo mismo que pasa con Esc (AC-3).

## Comparación con la prueba de concepto

| Observación | Prueba de concepto (2.1.331, Haiku) | Ahora (2.1.346) |
| --- | --- | --- |
| `progressToken` en `_meta` | Sí | Sí |
| El progreso reinicia el límite de 60 s | Sí, hasta 300 s | Sí, hasta 300 s |
| Paso a segundo plano a los 120 s, con la llamada viva | Sí; una sola `tools/call` hasta el final | Igual, con el mismo texto |
| Mensaje del progreso visible en la interfaz | Sí | Sí |
| Cancelación | El manejador se cancelaba al cortar el cliente; no se miró cómo llegaba | Petición HTTP abortada, sin `notifications/cancelled` |
| Arranque | `initialize` y transporte con estado | `server/discover` con la revisión 2026-07-28 y servidor sin estado; funciona sin `Mcp-Session-Id` |
| Extensión `io.modelcontextprotocol/tasks` en las capacidades | Declarada en `initialize` | Declarada en el `_meta` de cada `tools/call` en las sesiones interactivas (AC-1, AC-3 y AC-4); no aparece con `claude -p` (AC-2) |
| Paso del identificador de sesión | No se probó | 10 de 10 con Haiku y con Sonnet, con el `CLAUDE.md` |

## Consecuencias para las épicas siguientes

No cambia la arquitectura. Son notas para quien implemente la épica 3 y la historia 0.7:

1. **Cancelación (épica 3, AD-5).** Con Claude Code 2.1.346, la cancelación llega como petición abortada, y en ASP.NET Core se ve en el `CancellationToken` del manejador. AD-5 ya contempla los dos caminos. La gateway tiene que aplicar `CancelledByAgent` desde ese token, sin esperar `notifications/cancelled`.
2. **El `CLAUDE.md` es imprescindible (historia 0.7).** Sin la instrucción, el modelo no declara el objetivo y todo va a la sesión implícita, que retiene lo que no es de solo lectura (AD-6 falla de forma segura). Las instrucciones de 0.7 tienen que dejar claro que el `CLAUDE.md` del proyecto del agente debe cargarse, y explicar cómo comprobarlo: `/memory` lo muestra, y en el panel la sesión aparece con su objetivo en vez de como sesión implícita. No se averiguó por qué no se carga bajo `/tmp/claude-*`. Lo más probable es que Claude Code excluya su propio directorio temporal.
3. **Tasks (épica 3).** En modo interactivo, Claude Code declara la extensión de Tasks en cada llamada, pero el segundo plano de los 120 s no la usa: fue una sola `tools/call` abierta. AD-5 sigue siendo el único camino. La gateway no debe ofrecer tareas aunque el cliente las declare: el camino B queda en Deferred.
4. **Segundo plano (épica 3).** Para la gateway no cambia nada: la `tools/call` sigue abierta. Si la persona cierra Claude Code, la petición se aborta, y la gateway debe aplicar `CancelledByAgent`, igual que con Esc (prueba adicional). El umbral de 120 s es del cliente. Solo se cambia con una variable no documentada, y la gateway no tiene que depender de él.

### Lo que no se probó

El supuesto de AD-6 se comprobó en una sola tarea por modelo, de un solo turno. Quedan sin probar estos casos, que son los riesgos reales de «en cada llamada»:

- varios turnos;
- un cambio de objetivo (FR-9);
- la compactación del contexto (`/compact`), tras la que el modelo podría perder el identificador;
- los subagentes.

Si alguno falla, AD-6 falla de forma segura: la llamada va a la sesión implícita y se retiene. Conviene tenerlos en cuenta en las pruebas E2E de la épica 3.

## Cómo reproducirlo

```bash
~/.dotnet/dotnet build docs/validaciones/ad5-ad6/servidor
~/.dotnet/dotnet docs/validaciones/ad5-ad6/servidor/bin/Debug/net10.0/ServidorValidacion.dll --Prueba=<nombre>
```

Copia `.mcp.json` y `CLAUDE.ejemplo.md` (con el nombre `CLAUDE.md`) de `ad5-ad6/agente/` a una carpeta que no esté dentro de este repositorio, porque si no Claude Code carga también el `CLAUDE.md` raíz de Holdpoint. Tampoco puede estar bajo `/tmp/claude-*`, porque ahí Claude Code no cargó el `CLAUDE.md`. Ábrelo desde esa carpeta con `claude --model haiku --strict-mcp-config --mcp-config .mcp.json --allowedTools mcp__validacion`, sin `MCP_TOOL_TIMEOUT` y, si se lanza desde otra sesión de Claude Code, con `env -i` para no heredar sus variables `CLAUDE_CODE_*`. El servidor reinicia las tareas en cada arranque. Las trazas se van añadiendo al fichero que ya existe, así que hay que usar un `--Prueba` nuevo o borrar la traza anterior. `--EsperaSegundos` e `--IntervaloProgreso` (por defecto, 300 y 10) cambian la espera.
