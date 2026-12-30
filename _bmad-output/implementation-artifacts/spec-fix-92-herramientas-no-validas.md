---
title: 'Alta de un servidor MCP que declara herramientas no válidas'
type: 'bugfix'
created: '2026-12-30'
status: 'done'
route: 'dispatch'
---

# Herramientas que PostgreSQL no admite (Issue #92)

Fallo encontrado en la revisión de #90 y #91. Alcance aprobado por Francisco el 2026-12-30.

## Comportamiento

Si el servidor MCP declara alguna herramienta con datos que PostgreSQL no puede guardar, el alta responde `422 not_an_mcp_server` (código 3) con el motivo 6 (`Protocol`), y no queda ninguna fila. Hoy da 500, y el panel culpa a la pasarela. Casos:

- Carácter nulo (U+0000) en el nombre, la descripción, el esquema de entrada o las anotaciones.
- Un número fuera de rango en el esquema (`1e999999`).
- Un nombre demasiado largo para el índice único (9000 caracteres poco compresibles).

La misma respuesta se da si la lista de herramientas está mal formada y el cliente MCP no la puede leer (ampliación aprobada por Francisco el 2026-12-30). Hoy da el código 2 con el motivo 7, «No se pudo conectar», aunque el servidor sí responde:

- Nombre de herramienta `null`.
- `inputSchema` igual a `[]` o `null`.
- Un elemento `null` en la lista `tools`.

El resto sigue igual: un nombre de herramienta repetido o en uso da `409 tool_conflict`, y un fallo de la propia base de datos (por ejemplo, parada) sigue siendo un error de la gateway, no del servidor MCP.

No hay códigos, motivos ni textos nuevos: es la respuesta que ya da un servidor cuyas respuestas no siguen el protocolo.

La gateway registra un aviso con el SQLSTATE, sin la excepción, porque su mensaje puede citar datos del servidor. Nunca registra la credencial.

## Fuera

- Limitar la longitud de los datos de las herramientas más allá de lo que admite PostgreSQL.

## Pruebas

`tests/Holdpoint.Gateway.Tests/RegistrationInvalidToolsTests.cs` (integración), y, tras la revisión, `RegistrationInvalidToolsReviewTests.cs` y `RegistrationMalformedToolsTests.cs`; ficheros nuevos. Las congeladas no se tocan.

## Código

- `src/Holdpoint.Gateway/Adapters/ServerRepository.cs`: `InsertAsync` devuelve un resultado nuevo, `InsertOutcome.InvalidTools`, cuando PostgreSQL rechaza los datos (clases de SQLSTATE 22, datos no válidos, y 54, límite superado).
- `src/Holdpoint.Gateway/Core/RegistrationService.cs`: lo traduce a código 3 y motivo 6.
- `src/Holdpoint.Gateway/Adapters/McpProbe.cs`: un fallo al leer la lista de herramientas, ya conectado, es de protocolo.
- `docs/api.md` y `ConnectionFailureReason.Protocol`: el motivo 6 incluye este caso.

## Revisión

Corregidos: no quedaba rastro del rechazo en el log, ninguna prueba comprobaba que el INSERT del servidor queda fuera, y los documentos no recogían el caso.

Sin corregir, a la espera de decisión (anterior a este cambio; no guarda nada):

- Dos altas simultáneas con las mismas herramientas en distinto orden pueden acabar en un interbloqueo de PostgreSQL (40P01), en vez de `409 tool_conflict`. Muy improbable.
