# Epic 2 Context: Políticas

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

El administrador decide qué puede hacer cada herramienta, partiendo de la política que Holdpoint propone según su riesgo. Hasta ahora la ficha del servidor solo muestra la clasificación y la política efectivas; con esta épica se pueden cambiar desde el panel. Va completa y antes que la épica 3 (cambio del 2026-12-31), que así puede probarse con políticas puestas desde el panel. Pertenece a la entrega final. Límite de calendario: si no está terminada al acabar el fin de semana del 2 y 3 de enero, se deja la 2.2 y se pasa a la épica 3.

## Stories

- Story 2.1: Cambiar la política de una herramienta
- Story 2.2: Corregir la clasificación de una herramienta

## Requirements & Constraints

- **Política manual.** Cada herramienta tiene una sola política: permitir, bloquear o pedir aprobación. La que pone el administrador manda sobre la propuesta.
- **Política propuesta.** Solo lectura → permitir; destructiva → pedir aprobación; normal → permitir (con supervisor); sin anotar → pedir aprobación. Es una regla fija, no configurable.
- **Clasificación corregida.** Al corregirla, la política propuesta se recalcula; una política manual no cambia. Basta con clasificar una vez: la corrección sobrevive a las relecturas, aunque cambien las anotaciones.
- **Sin vuelta atrás.** Una política o una clasificación manual no vuelve a «Propuesta» ni a la derivada: ni la API admite `null` ni el panel ofrece quitarla.
- **Retiradas.** Una herramienta retirada no se puede cambiar, pero conserva sus ajustes y los recupera si reaparece.
- **Roles.** Solo el administrador cambia políticas y clasificaciones. Sin ese rol, la API responde `403` y los selectores no se ven. Nada se desactiva por rol: lo que no se puede usar no se muestra.
- **Fuera de esta épica.** El efecto en el agente (el cambio vale para las llamadas siguientes, sin reiniciar) se implementa y se comprueba en la épica 3.
- **Idioma.** Salidas del sistema (logs, `ProblemDetails`, excepciones, textos del OpenAPI) en inglés; comentarios y documentación en español; textos de la interfaz con `t()`, en el fichero de textos.
- **Pruebas.** TDD, una prueba por criterio, escrita antes por un subagente aislado; quien implementa no puede cambiarla. En el bff: transformers sin E/S, controllers con el bff en memoria e integración con Testcontainers (`Category=Integration`) para los repositorios. En el panel: Vitest y Testing Library.

## Technical Decisions

- **Contrato.** Los dos endpoints son de administrador y devuelven la herramienta completa (`Tool`), con los valores efectivos y su origen:
  - `PUT /api/tools/{id}/policy`, con `{ policy }` obligatorio.
  - `PUT /api/tools/{id}/classification`, con `{ classification }` obligatorio.
  - Errores: `400 invalid_request` (falta el valor, es `null` o está fuera del enumerado) y `404 tool_not_found` (código 7; no existe o está retirada).
- **Valores efectivos.** Clasificación = `classification_override ?? derived_classification`. Política = `policy_override ?? Domain.ProposedPolicy(clasificación efectiva)`. La propuesta se calcula y nunca se guarda; por eso el recálculo de la 2.2 no necesita escribir la política. La regla vive solo en `Holdpoint.Domain`: ni el SQL ni el panel la repiten.
- **Datos.** `tool_settings` ya existe, con las dos columnas y los permisos del bff: no se prevé ninguna migración.
  - Hay fila solo si el administrador cambió algo; el primer cambio la crea.
  - Cada operación escribe solo su columna: guardar la política no toca `classification_override`, ni al revés.
  - `updated_by` es el `displayName` en el momento del cambio y `updated_at`, la hora de PostgreSQL. Los dos son comunes a ambos ajustes: reflejan el último cambio de cualquiera.
- **Escritor único.** El bff escribe `tool_settings`; la gateway solo la lee. `tools` es de la gateway y el bff solo puede leerla. Estos cambios no pasan por la gateway.
- **bff en capas.** `ToolsController` para el recurso, contratos en `Presentation/`, `ToolTransformer` puro, lógica en `Services/` y acceso en `Data/`. Las entidades no llegan al controller.
- **SQL.** Solo en `db/queries/bff/`, un fichero `<tabla>_<operación>.sql` por consulta, con comentario en español y parámetros con nombre.
- **OpenAPI.** `docs/openapi.yaml` se regenera desde el código y se añade al commit. Estos endpoints no están en `docs/openapi-objetivo.yaml`; su referencia es `docs/api.md`.
- **Panel en capas.** `PolicySelect` y `ClassificationSelect` van en `components/`, y los primitivos `Select` y `SavedHint`, en `ui/`. Los componentes reciben datos por props y avisan por *callbacks*; las peticiones (TanStack Query) son de la página. Estilos solo con los tokens semánticos.
- **Storybook.** Una historia por componente con sus variantes principales, no una por estado, aunque la arquitectura y los tickets pidan más.

## UX & Interaction Patterns

- **Dónde.** En la tabla de herramientas de `/servers/{id}`, un selector nativo por ajuste y herramienta, con el estilo de `campo-texto`.
- **Guardar.** Se guarda al cambiar, sin botón. «✔ Guardado» aparece junto al control unos segundos y se anuncia al lector de pantalla. No hay avisos emergentes ni diálogos de confirmación.
- **Marca.** Junto a la política, «Propuesta» o «Manual», sin color propio. Al corregir la clasificación con la política en «Propuesta», la política cambia sola y la marca sigue igual.
- **Fallo.** El selector vuelve al valor anterior, con el error al lado. Textos, según el código:
  - 7: «Esta herramienta ya no existe. Vuelve a leer las herramientas.»
  - 12: «No tienes permiso para hacer esto.»
  - 19: «No se pudo guardar: faltan datos o no son válidos.»
  - Sin código o sin respuesta: «No se pudo completar. Inténtalo de nuevo.»
  - `401`: sin texto; lleva a `/login` y después vuelve a la ficha.
- **Accesibilidad.** Cada selector se etiqueta con su herramienta («Política de delete_task»). Foco visible, todo con teclado y ningún estado que dependa solo del color.

## Cross-Story Dependencies

- La épica se apoya en la 1: `tool_settings`, `GET /api/servers/{id}`, `ToolTable`, `PolicyMark` y la política propuesta (1.2), y la relectura, que respeta los ajustes (1.3).
- La 2.1 va primero: trae el recurso `Tools` del bff, la escritura de `tool_settings` y los primitivos `Select` y `SavedHint`, que reutiliza la 2.2.
- La 2.2 depende de la política manual de la 2.1 para comprobar que corregir la clasificación no la cambia.
- La épica 3 lee estos ajustes en cada llamada, sin caché, y aplica el bloqueo y la retención.
