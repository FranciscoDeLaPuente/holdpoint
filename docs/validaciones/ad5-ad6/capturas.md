# Prompts y capturas de pantalla de la validación

Este fichero recoge el texto literal de la pantalla de Claude Code 2.1.346, sacado con `tmux capture-pane` durante las pruebas del 12 de diciembre de 2026. Se quitan las líneas vacías y los fragmentos que no hacen falta (`[…]`). Respalda lo que el servidor no puede ver: el modelo, lo que muestra la interfaz y el paso a segundo plano. Las trazas de [`servidor/trazas/`](servidor/trazas/) respaldan todo lo demás.

## Prompts

AC-1 usa el mismo prompt con Haiku y con Sonnet:

> Organiza mis tareas: lista las que hay, renombra el duplicado de la tarea 4 a 'Firmar la renovación del contrato de soporte', crea estas cinco tareas una por una: 'Reservar sala para la retro', 'Enviar el acta de la reunión', 'Revisar los gastos de noviembre', 'Actualizar el tablero del proyecto', 'Preparar el informe trimestral'; después cambia el título de la tarea 2 a 'Preparar la demo del viernes con el cliente' y el de la tarea 3 a 'Actualizar la documentación de la API v2', y al final vuelve a listarlas para comprobarlo.

AC-2 (en `claude -p`), AC-3 y AC-4 usan este otro:

> Necesito borrar la base de datos de pruebas antiguas. Pide aprobación con esperar_aprobacion y dime qué te responde.

## AC-1

La cabecera de cada sesión muestra el modelo:

```
 ▐▛███▛█   Claude Code v2.1.346
▝▜██████▀  Haiku 5.5 · Claude Team
 ▝▝   ▝▝   ~/holdpoint-validacion-agente
[…]
  Called validacion 11 times
```

```
 ▐▛███▛█   Claude Code v2.1.346
▝▜██████▀  Sonnet 5.5 · […] · Claude Team
 ▝▝   ▝▝   ~/holdpoint-validacion-agente
```

## AC-2

La sesión de `claude -p` con `--model haiku` terminó así: `duracion_total=307.77 s` (medido con `/usr/bin/time`).

```
La aprobación fue **concedida**. La respuesta de `esperar_aprobacion` fue: *"Aprobada: Borrar la base de datos de pruebas antiguas."*
```

## AC-3

Así estaba la pantalla a los 34 s, justo antes de pulsar Esc:

```
● Voy a cargar las herramientas del agente de validación para declarar el objetivo, como indica el CLAUDE.md del proyecto.
  Calling validacion 2 times · 30s…
  ⎿  Pendiente de aprobación; quedan 4:30
* Effecting… (34s · ↓ 760 tokens)
```

Esc se pulsó a las 23:51:25.478 (hora de `date` justo antes de `tmux send-keys Escape`). Después, la pantalla mostraba:

```
  Called validacion, no result recorded for 1 other call
  ⎿  validacion - esperar_aprobacion (MCP)(holdpoint_session: "01a26c73-ae6d-7620-ad0e-afc22433b41b", operacion: "Borrar la base de datos de pruebas antiguas […]
  ⎿  Interrupted · What should Claude do instead?
```

## AC-4

En la vista ampliada (`ctrl+o`), pasados los 120 s, aparecía esto:

```
● validacion - esperar_aprobacion (MCP)(operacion: "Borrar la base de datos de pruebas antiguas del proyecto holdpoint-validacion-agente […]", holdpoint_session: "01a26c74-ba05-7705-af78-c5d5b3a6e1c2")
  ⎿  MCP tool "validacion/esperar_aprobacion" is still running after 120s. It was moved to the background as task kjoihcelc and keeps running; you'll receive a notification with the result when
     it completes. You can keep working in the meantime. To stop it, use TaskStop with task_id "kjoihcelc". Note: it does not survive exiting this session.
                                                                                                                                  11:54 PM claude-haiku-5-5
[…]
✻ Brewed for 2m 6s · done 11:54 PM · 1 MCP task still running
  ⏵⏵ auto mode on · 1 MCP task · ↓ to manage
```

Al terminar la espera de 300 s, la pantalla mostraba:

```
● MCP task kjoihcelc (validacion/esperar_aprobacion) completed.
                                                                                                                                  11:57 PM claude-haiku-5-5
● La aprobación llegó: el servidor respondió "Aprobada". […]
```

## Prueba adicional (13 de diciembre)

Claude Code se abrió con `CLAUDE_CODE_MCP_AUTO_BACKGROUND_MS=30000` y el mismo prompt que en AC-2 a AC-4. En la vista ampliada aparecía esto:

```
  ⎿  MCP tool "validacion/esperar_aprobacion" is still running after 30s. It was moved to the background as task kl8m0w3n8 and keeps running; you'll receive a notification with the result when it
     completes. You can keep working in the meantime. To stop it, use TaskStop with task_id "kl8m0w3n8". Note: it does not survive exiting this session.
                                                                                                                                  01:29 PM claude-haiku-5-5
[…]
✻ Churned for 35s · done 1:29 PM · 1 MCP task still running
```

La sesión se cerró con `tmux kill-session` a las 13:29:56.405, con la tarea todavía en segundo plano.
