## Índice

- [Uso de la IA en el proyecto](#uso-de-la-ia-en-el-proyecto)
- [Registro por hitos](#registro-por-hitos)

1. [Descripción general del producto](#1-descripción-general-del-producto)
2. [Arquitectura del sistema](#2-arquitectura-del-sistema)
3. [Modelo de datos](#3-modelo-de-datos)
4. [Especificación de la API](#4-especificación-de-la-api)
5. [Historias de usuario](#5-historias-de-usuario)
6. [Tickets de trabajo](#6-tickets-de-trabajo)
7. [Pull requests](#7-pull-requests)

---

## Uso de la IA en el proyecto

**Prompts clave**

Los cinco flujos que fueron el núcleo del proyecto hasta la entrega 1, uno por fase. Cada uno enlaza a su hito, con el prompt completo y lo que produjo.

| Fase | Flujo | Prompt | Hito |
| --- | --- | --- | --- |
| Implementación | Prueba de concepto en vibe coding, sin dejar que el modelo invente la API del SDK | «[…] Usa el SDK oficial de MCP para C#. Antes de escribir código, comprueba en el paquete instalado o en sus ejemplos oficiales cómo se llaman de verdad las clases y los métodos de esa versión. Si algo no existe, para y dímelo; no lo inventes. […]» | [Prueba de concepto](#2026-11-24--prueba-de-concepto-de-la-pasarela) |
| Diseño | Arquitectura con `bmad-architecture` en modo guiado: cada decisión de peso, con sus alternativas, la elige Francisco | «B. quiero módulos distibuidos, searación clara de responsabilidades. Si se necesita alta disponibilidad, […] no quiero rehacer todo el sistema.» | [Sesión 5](#2026-11-28--sesión-5-arquitectura-con-bmad) |
| Pruebas | TDD impuesto a `bmad-build`: un subagente aislado escribe una prueba por criterio antes del código | «queiro que las pruebas las genere una subagente aislado del contexto. Quiero una prueba por cada criterio de aceptación. COn el ciclo completo de TDD […]» | [Revisión de coherencia](#2026-11-28--revisión-de-coherencia-antes-de-las-historias) |
| Análisis y planificación | Épicas, historias y 77 Issues, con una parada para revisar antes de crear nada | «Criterios de aceptación comprobables, uno por cada consecuencia de su FR, porque cada uno será una prueba (TDD con subagente aislado). […] PARA aquí: enséñame el resumen de épicas e historias […]» | [Sesión 6](#2026-11-30--sesión-6-épicas-historias-y-tickets) |
| Revisión | README compuesto desde los artefactos y repaso de coherencia con un subagente aislado que solo lee | «Repaso de coherencia, en un subagente aislado con Opus que solo lea el README, los artefactos y la lección 1 […] Dame los hallazgos por gravedad y espera a que decida.» | [Sesión 7](#2026-12-01--sesión-7-readme-de-la-entrega-1) |

**Herramientas**

| Herramienta | Para qué |
| --- | --- |
| Claude en claude.ai (proyecto «ai4devs -TFM», con las lecciones del curso como fuentes) | Análisis previo: elección de la idea, visión de producto y plan de arranque |
| Claude Code (CLI) en WSL | Trabajo en el repositorio: arnés, prueba de concepto, documentación con BMAD y, en la entrega 2, el código |
| GitHub CLI (`gh`), lanzado desde Claude Code | Etiquetas, Issues y hitos del repositorio (la API de hitos con `gh api`); en la sesión 6, los 77 Issues con la API GraphQL y la configuración de fusión del repositorio |
| `tmux` y `claude -p`, lanzados desde Claude Code | Probar la pasarela con un Claude Code real, en modo no interactivo y en una sesión interactiva |
| BMAD Method 6.12.4 (módulo BMM) | Método para brief, PRD, UX, arquitectura, épicas e historias, a partir de la sesión 3; en la revisión de coherencia, también su mesa de agentes (party mode) y la personalización de `bmad-build` |
| gitleaks 8.30.1, desde los hooks de git | Rechazar cualquier commit con secretos; se pasó también por todo el historial del repositorio |
| Chromium sin interfaz, desde un script del arnés | Comprobar las maquetas y generar las capturas de las pantallas para el README |

**Modelos**

| Modelo | Tareas |
| --- | --- |
| Claude Opus 5.5 | Análisis previo en claude.ai, sesión 1 en Claude Code (84 respuestas) y sesión 3, brief y PRD con BMAD (129 respuestas, más 6 subagentes de revisión); sesión 4, UX del panel (unas 120 respuestas, más los subagentes de redacción y de revisión); sesión 5, arquitectura (126 respuestas, más 6 subagentes de investigación y revisión con 154); revisión de coherencia (616 respuestas, más 6 subagentes con 197: cuatro revisores en paralelo y dos editores); revisión de readiness antes de las épicas (131 respuestas, más 4 subagentes revisores con 114); tipos de issue y paleta de tokens (123 respuestas); sesión 6, épicas, historias, readiness e Issues (125 respuestas); ajustes tras la sesión 6, con las reglas de LIDR (144 respuestas); sesión 7, README de la entrega 1 (140 respuestas, más 25 al cierre de la sesión anterior para preparar su prompt, y un subagente revisor de coherencia con 75); entrega 1, con la comprobación final y la rama de entrega (unas 90 respuestas, con el cierre de la sesión 7); texto del Typeform (81 respuestas); arranque de la implementación, con la fusión de la prueba de concepto y el cambio de Playwright con `bmad-correct-course` (unas 105 respuestas); inicio de la épica 0, con el flujo de ramas y la spec de la historia 0.1 con `bmad-build` (128 respuestas, más un subagente que compiló el contexto de la épica con 18); épica 0, de la historia 0.1 a la 0.7, la revisión adversarial y la CI (1.562 respuestas, más 616 de subagentes de revisión y de compilación del contexto); cierre de la épica 0, revisión de la entrega 1, replanificación y spec 1.1.1 (455 respuestas, más 112 de subagentes de revisión y de compilación del contexto); spec 1.1.2, el bff de la historia 1.1 (366 respuestas, más 53 de tres subagentes de revisión) |
| Claude Opus 5.6 | Resto de la épica 1, desde la spec 1.1.3: orquestación de `bmad-build`, arreglos, pruebas manuales guiadas y cierre de la épica (unas 1.000 respuestas en cuatro sesiones, más unas 370 de subagentes, sobre todo de revisión). Épica 2: replanificación, orquestación de las dos historias, comprobaciones y pull request (unas 470 respuestas en tres sesiones, más unas 250 de subagentes, sobre todo de revisión) |
| Claude Sonnet 5.6 | Resto de la épica 1: subagentes, sobre todo los autores de pruebas aislados y los implementadores (unas 460 respuestas). En la épica 2, los mismos papeles (unas 210 respuestas) |
| Claude Sonnet 5.5 | Prueba de concepto en Claude Code (228 respuestas): servidor de ejemplo y pasarela en .NET, Issue, etiquetas e hitos con `gh`, pruebas, `CLAUDE.md` y `docs/entrada-bmad.md`. En la sesión 3, las 8 primeras respuestas antes de cambiar a Opus y el subagente que buscó y comparó alternativas en la web. En la sesión 4, los tres subagentes que generaron el HTML de las direcciones visuales y las maquetas. En la revisión de coherencia, el subagente que generó las maquetas de Entrar y Sesiones (15 respuestas). En la sesión 6, los dos subagentes que redactaron en paralelo los tickets de las épicas 0, 2, 3, 4 y 5 (41 respuestas). En la épica 0, los autores de pruebas aislados, los implementadores y la revisión de secretos (439 respuestas en subagentes). En la spec 1.1.1, el autor de pruebas, el implementador y la documentación del código público (173 respuestas); en la 1.1.2, el autor de pruebas, el implementador y la revisión de secretos (126 respuestas con Sonnet 5.5 y 16 con Sonnet 5.6). Previsto también para `/registro-ia` |
| Claude Haiku 5.5 | Como cliente de prueba: el Claude Code que se conectaba a la pasarela en las comprobaciones (67 respuestas). En la sesión 5, el subagente que leyó el changelog de MCP en la web (7 respuestas). En la épica 0, búsquedas en subagentes (11 respuestas), y en la épica 1, otras 17. No generó código ni documentos del repo |

**Contexto avanzado**

- `CLAUDE.md`: resumen del proyecto, alcance del MVP, calendario, reglas (hasta la entrega 1, `main` sin código; desde el inicio de la épica 0, ramas por work item, `epic/` desde `main` y `task/` desde su épica, y todo entra en `main` por pull request; nada de secretos), convenciones de ramas y commits y cuándo actualizar este registro.
- Skills propias: `/registro-ia` (redacta este fichero, con Sonnet) y `/revision-adversarial` (revisión hostil del diff de la rama, con Opus y en contexto aislado).
- Hooks: `UserPromptSubmit` captura cada prompt en `.registro-ia/`; `PreToolUse` bloquea ramas y commits que no siguen las convenciones; el hook `commit-msg` de git valida también los commits manuales. Las reglas viven en un solo fichero, `.githooks/convenciones.py`.
- En la prueba de concepto los hooks hicieron su trabajo: bloquearon cinco intentos de commit con el asunto de más de 72 caracteres, y hubo que acortarlos.
- BMAD 6.12.4 instalado con 29 skills para Claude Code, conversación y documentos en español.
- En la sesión 3 se usaron `bmad-product-brief`, `bmad-prd` y `bmad-review` (lentes de estructura y redacción). Cada artefacto lleva una `.memlog.md` con todas las decisiones y un anexo con el detalle técnico para los pasos siguientes. Las búsquedas y revisiones se hicieron con subagentes en contexto aislado: búsqueda de alternativas en la web, contraste del PRD con sus entradas y revisión con la lista de calidad de BMAD.
- En la sesión 4 se usó `bmad-ux`, que separa el aspecto (`DESIGN.md`, con tokens) del comportamiento (`EXPERIENCE.md`). Las opciones visuales y las maquetas se generaron en HTML con subagentes y se comprobaron con capturas de Chrome sin interfaz. La revisión se hizo con la rúbrica de BMAD en un subagente aislado.
- En la sesión 5 se usó `bmad-architecture` en modo guiado: las decisiones de peso se presentaron con sus alternativas y las eligió Francisco. Cada decisión, versión y suposición quedó en la `.memlog.md`. Las versiones y el soporte del SDK de MCP se comprobaron en la web con subagentes. La revisión final la hicieron cinco subagentes en paralelo y aislados: contraste con el PRD, contraste con la UX, lista de calidad de BMAD, verificación de tecnologías y un ataque adversarial. Esa revisión encontró que la revisión 2026-07-28 de MCP elimina `Mcp-Session-Id`, y la decisión de sesión se rehízo.
- Un hook `pre-commit` de git y el `PreToolUse` de Claude Code rechazan los commits directos en `main`; hasta la entrega 1, los cambios se integraban con `git merge --no-ff`. Desde el inicio de la épica 0, un hook `pre-merge-commit` rechaza también los merges locales en `main`, el `PreToolUse` comprueba de qué rama parte cada `epic/` y `task/`, y `main` está protegida en GitHub: todo entra por pull request.
- En la revisión de coherencia se añadieron:
  - **TDD obligatorio** con `bmad-customize`: una personalización de `bmad-build` y `bmad-build-auto` en `_bmad/custom/`. Un subagente aislado escribe una prueba por criterio de aceptación y la ve fallar; otro implementa sin tocarlas; el orquestador comprueba los hashes de las pruebas y ejecuta la suite.
  - **Protección de secretos en cuatro capas:** `permissions.deny` y bloqueo por shell en Claude Code, gitleaks en el hook `pre-commit`, gitleaks en CI (entrega 2) y un revisor `secrets-hunter` añadido a la revisión de BMAD.
  - **Revisiones con subagentes aislados:** cuatro revisores en paralelo (producto, PRD frente a UX, arquitectura y datos con API) y, al final, la mesa de los cinco agentes de BMAD (`bmad-party-mode`) limitada a pulir, con la regla de calendario y alcance.
  - **Un script del arnés** (`.claude/scripts/capturas-ux.py`) que regenera las capturas del README desde las maquetas.
  - Los hooks se aplicaron también al propio agente: bloquearon dos comandos que nombraban la salida de emergencia y uno cuyo mensaje de commit nombraba el fichero de entorno, y un asunto de 73 caracteres.

- En la épica 0, `bmad-build` aplicó el TDD con autor de pruebas aislado, hashes y revisión con cuatro capas en cada spec. `/revision-adversarial` revisó la épica entera antes de su pull request. La CI quedó en dos workflows: `ci.yml` en cada push (compilar, probar y gitleaks) y `humo.yml` en las pull requests hacia `main`, con «Humo (Linux)» como check requerido.
- En la historia 1.1 se fijaron dos normas, que están en `CLAUDE.md` y en las normas fijas de `bmad-build` y `bmad-build-auto`. La primera: todo lo público se documenta con comentarios XML o TSDoc, y CS1591 es error al compilar `src/`. La segunda, de idioma: el código y toda salida del sistema en inglés, los comentarios y la documentación en español, y la interfaz en el idioma elegido. Además, el orquestador ejecuta las suites proyecto a proyecto con un límite de memoria (`systemd-run`) desde que un fallo de ApiExplorer saturó WSL.
- En el resto de la épica 1, los cambios que pidió Francisco al probar el producto siguieron el mismo camino que las historias: Issue, UX actualizada, pruebas en rojo de un autor aislado, implementación y revisión. Lo que jsdom no puede comprobar (foco, `Esc`, clic en el fondo) se probó en Chromium sin interfaz.
- En la épica 2, las pruebas que nacían en verde se comprobaron con errores introducidos a propósito en una copia fuera del repo. Los hallazgos de cada revisión quedaron en la spec con su veredicto y su evidencia, también los rechazados.

**Fases del ciclo de vida**

| Fase | Estado |
| --- | --- |
| Análisis | Cubierta: matriz de nueve ideas y visión de producto (claude.ai); brief con comparación de alternativas y PRD con 23 requisitos funcionales (BMAD) |
| Diseño | Cubierta: plan de arranque, UX del panel con BMAD (`DESIGN.md`, `EXPERIENCE.md` y maquetas de las ocho pantallas), arquitectura con BMAD (24 decisiones), modelo de datos (`docs/modelo-datos.md`), API (`docs/api.md`) y contrato OpenAPI de tres endpoints (`docs/openapi.yaml`, y desde la sesión 6 su copia objetivo `docs/openapi-objetivo.yaml`); épicas e historias con BMAD (6 épicas, 25 historias y 194 criterios de aceptación) y 77 Issues en GitHub |
| Implementación | Cubierta en parte: prueba de concepto (servidor de ejemplo y pasarela en .NET 10), fusionada en `main` tras la entrega 1. Con `bmad-build`, la épica 0 completa: solución .NET 10, bff con cookie y roles, panel React, servidor de ejemplo, migraciones y configuración de ejemplo de Claude Code, en `main` por la pull request #81. Épica 1 completa: registrar un servidor MCP, ver sus herramientas y volver a leerlas, en la base de datos, la gateway, el bff y el panel. Épica 2 completa: cambiar la política de cada herramienta y corregir su clasificación, en el bff y el panel |
| Pruebas | Cubierta en la épica 0: pruebas unitarias y de integración con Testcontainers, Vitest y Storybook en el panel y humos de `tests/smoke/`, escritas por un autor aislado antes del código, más `/revision-adversarial`. La épica 1 sigue el mismo ciclo y suma pruebas a mano con servidores MCP reales y comprobaciones en Chromium. En la épica 2 se añadieron los errores a propósito para comprobar que las pruebas los detectan. Antes: ocho comprobaciones de la prueba de concepto contra un Claude Code real (`-p` e interactivo). Definida la estrategia: TDD obligatorio con pruebas de un subagente aislado (una por criterio de aceptación), integración con Testcontainers, prueba de contrato del OpenAPI, Storybook y E2E de SM-1 y SM-2. Previstas: `/revision-adversarial` y tests E2E de la entrega final, más un E2E de navegador con Playwright que aprueba desde la Bandeja, incorporado tras la entrega 1 a la historia 3.8 (AC-6, ticket #79) con `bmad-correct-course` |
| Despliegue | Diseñado con IA: docker-compose con redes aisladas, volúmenes persistentes, copia con `pg_dump` y CI en Linux y Windows (arquitectura), y la guía de despliegue del README (sesión 7). En la épica 0 se implementaron con IA el compose, las migraciones y la CI en Linux y Windows, con los humos en las pull requests hacia `main` como check requerido |
| Mantenimiento | Iniciada: hooks que hacen cumplir las convenciones y bloquean los secretos (gitleaks), registro automático de la IA y script que regenera las capturas. En la historia 1.1, YamlDotNet actualizado por una vulnerabilidad conocida y la documentación del código público exigida al compilar |

## Registro por hitos

### 2026-11-19 a 2026-11-23 · Análisis previo en claude.ai

**Qué se hizo:** nueve ideas de proyecto puntuadas con una matriz de ocho criterios sacados de la lección 1; la visión de producto de la torre de control (Holdpoint), con alcance, principios y prueba de concepto; la adaptación del plan a la lección 2; y el plan de arranque en Claude Code (`docs/plan-arranque.md`).

**Herramienta y modelos:** Claude en claude.ai, con las lecciones del curso como fuentes del proyecto. Claude Opus 5.5 en todas las conversaciones.

**Prompts clave:** las conversaciones se hicieron en claude.ai y no se capturaron textualmente; el resultado está en `docs/vision/vision-producto.md` y `docs/plan-arranque.md`.

**Criterio humano:**

- BMAD trabaja con su estructura estándar y la entrega se compone después a partir de sus artefactos, en lugar de obligarlo a escribir en `docs/`.
- La prueba de concepto se hace sin BMAD, para no meter ceremonia en una prueba rápida.
- El agente de la prueba de concepto prepara la entrada de BMAD.
- Los tickets salen del desglose de BMAD, no se escriben a mano.
- Se cuestionó la recomendación de no hacer fork del repo oficial. Se mantuvo porque un fork trae los Issues desactivados y propone las PR contra el repo de LIDR.
- Se incluye el paso de UX de BMAD para el panel, una parte del método que Francisco no había usado porque suele trabajar en backend.

**Commits:** ninguno; trabajo previo al repositorio.

### 2026-11-23 · Sesión 1: repositorio y arnés

**Qué se hizo:** rama `main`, `README.md` y `Prompts.md` de la plantilla de LIDR, `.gitignore` y `.editorconfig`; instalación no interactiva de BMAD 6.12.4 en español; `CLAUDE.md`; registro de IA automático (hook de captura, skill `/registro-ia` y retención de transcripciones a 180 días); convenciones de ramas y commits reforzadas con hooks de Claude Code y de git; skill `/revision-adversarial`. Se comprobó que el hook captura los prompts, que bloquea una rama (`prueba`) y un commit (`cosas`) mal formados y que `/bmad-help` responde.

**Herramienta y modelos:** Claude Code (CLI) en WSL, con Claude Opus 5.5 (84 respuestas en la sesión).

**Prompts clave:**

1. «Lee docs/plan-arranque.md y ejecuta la sesión 1. Antes de tocar nada, dame el plan paso a paso y dime qué necesitas de mí, por ejemplo si el instalador de BMAD lo lanzo yo. Respeta las reglas de «Alcance y calendario».» → Plan de la sesión en modo planificación, con las preguntas sobre la plantilla, el instalador y la rama antes de tocar nada.
2. «Reglas de alcance: las que mencionas. el Alcance lo tienes en el fichero @docs/vision/vision-producto.md» (al rechazar el primer plan) → El plan y `CLAUDE.md` enlazan el alcance y lo que queda fuera del MVP en la visión.
3. «tambien crearemos una skill de revision adversial, reglas de nombrado de rams, y de commit. estas 2 últimas las reforzaremos con un hook que verifique el formato antes de crear una rama y hacer un commit respectivamente» → `.githooks/convenciones.py`, hooks `PreToolUse` y `commit-msg` y la skill `/revision-adversarial`.

**Criterio humano:**

- Rechazó el primer plan para señalar que el alcance está en la visión de producto: quería evitar desvíos del MVP.
- Añadió la revisión adversarial y las convenciones de ramas y commits con hooks para que la disciplina no dependa de él, para que el código generado lo revise una mirada distinta de la del agente que lo escribió y porque la entrega valora ese contexto avanzado.
- Limitó la revisión adversarial al código porque BMAD ya trae sus propias revisiones de documentos.
- Pidió que el agente lanzara el instalador de BMAD en modo no interactivo para que fuera reproducible y quedara registrado.
- Eligió las convenciones propuestas: ramas `<tipo>/<slug>`, Conventional Commits en español y validación de commits doble (Claude Code y `commit-msg` de git). Dio la URL del repo de la plantilla y aprobó renombrar `master` a `main`.

**Commits:** commit de cierre de la sesión 1 en `main`.

### 2026-11-24 · Prueba de concepto de la pasarela

**Qué se hizo:** un servidor MCP de ejemplo (`listar_tareas`, solo lectura, y `borrar_tarea`, destructiva) y una pasarela que hace de servidor para Claude Code y de cliente del servidor de ejemplo, en .NET 10 con el SDK oficial `ModelContextProtocol.AspNetCore` 2.4.0, por HTTP. Las cinco comprobaciones de «Supuestos a validar» salieron en verde (la quinta, medida: Claude Code corta a los 60 s). Después, las tres pruebas del cierre: las notificaciones de progreso reinician el límite de 60 s (P1), Claude Code declara la extensión de Tasks de MCP (P2) y el uso interactivo funciona igual, con matices de interfaz (P3). Además: etiquetas, hitos e Issue #1 en GitHub, las reglas de «Alcance y calendario» en `CLAUDE.md`, la revisión de coherencia de `CLAUDE.md`, y `docs/entrada-bmad.md` con resultados, hallazgos, caminos para la espera y estados de la llamada retenida. El Issue #1 quedó cerrado. El 26 de noviembre de 2026 Francisco decidió seguir con Holdpoint y lo anotó en el Issue.

**Herramienta y modelos:** Claude Code (CLI) en WSL con Claude Sonnet 5.5 (228 respuestas en la sesión). Claude Haiku 5.5 (67 respuestas) solo como cliente de prueba. La preparación del prompt se hizo antes en claude.ai.

**Prompts clave:**

1. «Sesión 2 del plan (docs/plan-arranque.md): prueba de concepto. Crea la rama poc/pasarela y trabaja solo en poc/. Sin BMAD, en vibe coding. […] Usa el SDK oficial de MCP para C#. Antes de escribir código, comprueba en el paquete instalado o en sus ejemplos oficiales cómo se llaman de verdad las clases y los métodos de esa versión. Si algo no existe, para y dímelo; no lo inventes. […]» → Servidor de ejemplo y pasarela. Los nombres se comprobaron en la documentación XML del paquete antes de escribir código; el único error de compilación en toda la prueba fue un `using` que faltaba.
2. «Antes de seguir: crea las etiquetas poc, backend, frontend y bd en GitHub con gh, y un Issue «Prueba de concepto de la pasarela» con la etiqueta poc, el objetivo, el enlace a «Supuestos a validar» de la visión y las cinco comprobaciones como lista de tareas. Referencia el Issue en todos los commits de poc/pasarela y marca cada comprobación cuando quede verificada.» → Cuatro etiquetas, el Issue #1 y los cuatro commits existentes reescritos con `Refs #1`.
3. «comprueba que claude.md no tenga reglas repetidas, analiza coherencia» → Informe con cinco solapes y tres incoherencias. La principal: la regla de modelos exigía `model:` en las skills, pero solo 2 de las 31 skills del repo lo llevan y las de BMAD no se editan. La corrección posterior («los modelos se fijaran en las skills que no sean de BMAD y/o escogiendolo en la sesion») deja la regla aplicable.
4. «lee poc/cierre-poc.md y ejecuta las tres pruebas pendientes, con una hora como máximo y el cierre» → P1 a P3 en unos 17 minutos (con una sesión interactiva manejada desde `tmux`), `docs/entrada-bmad.md` en `main` y el Issue #1 comentado y cerrado.

**Criterio humano:**

- Iniciativas de Francisco:
    - Llevar la prueba en GitHub desde el principio: Issue con las comprobaciones, etiquetas y un Project público. El Project es público para facilitar el acceso al revisor: [Holdpoint](https://github.com/users/FranciscoDeLaPuente/projects/2).
    - Pedir un documento de cierre con pruebas adicionales en lugar de dar la prueba por cerrada tras la comprobación 5.
    - Hacer la prueba en vibe coding y sin BMAD, para que no hubiera ceremonia (decidido al planificar).
- Propuestas de Claude en claude.ai que revisó y aceptó:
    - El prompt de la sesión: comprobar la API real del SDK antes de escribir código, dos herramientas en el servidor de ejemplo, prueba mínima sin base de datos, panel, tests ni Docker, y probar desde una sesión de Claude Code aparte.
    - Los hitos por entrega.
    - Las pruebas P1 a P3, con un límite de una hora.
- Decisiones tomadas durante la sesión, con su porqué:
    - Fijar la prueba de concepto el 24-25 de noviembre en toda la documentación: es lo primero que hay que hacer, porque es el estudio de viabilidad y determina la continuidad del proyecto.
    - Copiar las reglas de «Alcance y calendario» a `CLAUDE.md`: el alcance y el calendario son críticos en este proyecto. El calendario es la primera prioridad y, si corre riesgo, se recorta el alcance. Debe tenerse siempre presente.
    - Fijar los modelos en las skills propias o al abrir la sesión: economía de tokens, sin usar modelos más complejos de lo necesario. Es normal que el modelo de la sesión se quede sin cambiar por olvido, y fijarlo en las skills garantiza un uso racional.

**Commits:**

- `poc/pasarela` (reescritos para añadir `Refs #1`): `32a4032` pasarela que reenvía las llamadas; `6193c7c` comprobaciones 1, 2 y 3; `0ed7fda` bloqueo de `borrar_tarea`; `16ba7ea` tiempo de espera de Claude Code; `0e79b51` progreso y capacidades del cliente; `78c692c` resultados de P1 a P3; `5d2b4d8` integración de `main`.
- `main`: `32fee00` reglas de `CLAUDE.md`; `65385a4` plan y visión; `b452263` `docs/entrada-bmad.md`.

### 2026-11-26 y 27 · Sesión 3: brief y PRD con BMAD

**Qué se hizo:** antes de empezar, un hook `pre-commit` y una regla en el `PreToolUse` que impiden los commits directos en `main`. Después, el brief con `bmad-product-brief`, partiendo de `docs/entrada-bmad.md` y la visión: problema, solución, diferenciación frente a siete alternativas reales buscadas en la web (arbit, McpVanguard, Docker MCP Gateway, Permit, TrueFoundry, Consul y los permisos de Claude Code), usuarios, criterios de éxito, alcance y visión. Y el PRD con `bmad-prd`: cuatro recorridos de usuario, glosario, 23 requisitos funcionales en ocho funcionalidades, cinco no funcionales, métricas con contramétricas, orden de recorte, líneas futuras y cuatro preguntas abiertas para la arquitectura. El cierre de cada documento pasó por revisiones en subagentes aislados (contraste con las entradas, lista de calidad de BMAD y pulido de estructura y redacción), y se aplicaron sus hallazgos con el visto bueno de Francisco.

**Herramienta y modelos:** Claude Code (CLI) en WSL con BMAD 6.12.4. Claude Opus 5.5 en la sesión (129 respuestas) y en seis subagentes de revisión; Claude Sonnet 5.5 en las 8 primeras respuestas, hasta cambiar de modelo con `/model`, y en el subagente de búsqueda de alternativas.

**Prompts clave:**

1. «1. En mi opinion la diferencia la marca la ligereza del proyecto. Conbinado con que es libre y de código abierto. La combinación de la revisión humana, el revisor de intención con LLM, y el sistema de politicas ofrece control seguridad y agilidad. No conozco bien los productos del mercado. Delego en ti que los revises y compares con nuestra oferta. […]» → Búsqueda de alternativas en un subagente y la sección «Qué lo diferencia» del brief: ninguna pieza es nueva por separado; lo distintivo es integrarlas en un producto abierto y ligero.
2. «en el último punto ¿podriamos encajar distribuir harness a los agentes? […] ¿es tecnicamente posible?» y, poco después, «tengo una duda, lo de la "distribución de arnes" ahora que lo veo no me gusta tanto. parece un añadido poco integrado. tengo la sensación de que nos desvia del objetivo real» → La idea entró en la visión del brief y se retiró: trata de configurar al agente, no de controlar lo que hace.
3. «no entiendo la limitacion de un equipo de desarrollo ¿de donde viene ese limite?» → El agente reconoció que el límite de «un solo equipo» lo había deducido él. El PRD pasó a decir el límite real: sin aislamiento entre equipos o empresas.
4. «me gusta 1, pero eso nos lleva a un sistema de registro» (sobre identificar a cada agente con una credencial) y «los agentes ahora usaran un token y en el futuro se gestionaran desde el panel» → FR-10: agentes definidos en la configuración, sin pantalla de alta, y su gestión desde el panel como línea futura.

**Criterio humano:**

- Bloquear los commits directos en `main`: «red de seguridad, costumbre, disciplina». Aunque trabaje una sola persona, las ramas separan el trabajo y permiten llevar dos áreas a la vez sin mezclar el código. También son una red de seguridad frente a los agentes: no sería la primera vez que hay que tirar el trabajo por una deriva caótica, y no mezclarlo con la rama principal hasta estar seguro es lo mejor en todos los sentidos.
- Diferenciación: la ligereza y que sea libre y de código abierto; la comparación con el mercado se delegó en el agente.
- Lector del brief: además del tribunal, la comunidad open source. Todo proyecto abierto es candidato a ser mejorado y aprovechado por la comunidad; ese es el sentido del software libre.
- Retiró la «distribución del arnés» de la visión, que él mismo había propuesto, porque desviaba del objetivo real.
- Al leer el PRD detectó un límite que no venía de las fuentes (un solo equipo de desarrollo) y lo hizo corregir. También comprobó contra el brief que «las de solo lectura pasan directas» venía de la visión, lo que llevó a añadir en FR-7 que las anotaciones de MCP son pistas y no garantías.
- Quitó el límite de retardo de 100 ms: es un hándicap para un MVP y una decisión demasiado arbitraria. El retardo deseable es el menor posible, pero el soportable se sabrá más adelante.
- Eligió español con los textos preparados para traducir: dejar la base lista es barato; introducirla con el producto lanzado es caro y engorroso, y añadir idiomas después también es barato.
- No validó las líneas futuras que había añadido el agente (detectar cambios en las herramientas y exportar el registro): uno de los sentidos del MVP es que el propio cliente ayude a orientar la evolución del producto, y tenerlo todo decidido ocupa el backlog y restringe lo que el cliente demanda.
- Eligió tres roles fijos con usuarios de prueba, retener la llamada si no hay objetivo o si el supervisor falla, y una espera máxima de 5 minutos configurable.

**Commits:** `d993b5c` bloquea los commits directos en `main`; `a656e36` y `d0dfcce` anotan la decisión de seguir con Holdpoint; `f5db510` brief de producto y su anexo; `2d0d134` PRD y su anexo, en la rama `docs/brief-prd`.

### 2026-11-27 · Sesión 4: UX del panel con BMAD

**Qué se hizo:** con `bmad-ux`, partiendo del PRD y su anexo, la especificación de UX del panel en dos documentos. `DESIGN.md` define el aspecto: la dirección «Consola», con tokens de color en claro y oscuro y el contraste comprobado. `EXPERIENCE.md` define el comportamiento:
- siete pantallas con rutas en inglés y permisos por rol;
- la Bandeja en tiempo real, con contador en la pestaña, insignia y notificación del navegador;
- los estados y los recorridos UJ-1 a UJ-4.

Primero se generaron tres direcciones visuales en HTML (Consola, Sereno y Torre) para elegir. Después, maquetas de cinco pantallas (Bandeja, Sesión, Servidores con su alta, Servidor y Ajustes), en claro y oscuro. Una revisión con la rúbrica de BMAD dio 0 bloqueantes, 8 importantes y 14 menores; se corrigieron los 8 importantes y 11 de los menores. Todas las decisiones quedaron en la `.memlog.md`. El PRD cambió en un punto: FR-2 permite al responsable consultar las sesiones.

**Herramienta y modelos:** Claude Code (CLI) en WSL con BMAD 6.12.4. Claude Opus 5.5 en la sesión (unas 120 respuestas) y en dos subagentes: la redacción de los documentos y la revisión con la rúbrica. Claude Sonnet 5.5 en los tres subagentes que generaron el HTML: las direcciones visuales y las maquetas.

**Prompts clave:**

1. «lanzamos /bmad-ux con Opus, partiendo del PRD y su anexo, con el mismo enfoque ligero de las sesiones anteriores.» → Sesión por el camino rápido de BMAD, sin elicitación avanzada ni party mode: dos rondas de preguntas cerradas y documentos con las suposiciones marcadas.
2. «quiero un aviso pop-up en el navegador cuando aparezca una nueva peticion» y «al pulsar en el aviso me lleva a la pantalla de peticiones» → Notificación nativa del navegador, con permiso pedido desde un botón. Al pulsarla, el navegador vuelve a la pestaña del panel y abre la Bandeja con la petición resaltada.
3. «has quitado todas las cajas y lineas de separacion entre los objetos de la pantalla. La pantalla de sessions era mas clara. Aqui no sabes donde empieza una cosa y termina otra» → Se encontró un fallo en el CSS de las maquetas: un comentario cerrado dos veces anulaba los colores y los bordes. Desde entonces, las maquetas se comprueban con capturas antes de darlas por buenas.
4. «faltan las pantallas de servidores y ajustes» → Maquetas de Servidores (lista, alta, error y vacío), Servidor (clasificación, política y la marca Propuesta/Manual) y Ajustes, con el mismo estilo que el resto.

**Criterio humano:**

- **Dirección visual:** eligió Consola y pidió el modo oscuro. El modo oscuro es indispensable a día de hoy. El estilo elegido es claro y funcional, no desaprovecha el espacio y no carga la vista.
- **Notificación del navegador:** es importante que el operador reciba un aviso cuando llega una petición. El tiempo de respuesta es breve y no se puede esperar que el responsable esté siempre mirando la pantalla de peticiones o la aplicación.
- **Rutas en inglés:** el estándar es el inglés, lo que no impide que las interfaces se adapten al idioma del usuario.
- **Más separación entre líneas** dentro de cada petición: ayuda a descansar la vista de forma barata, da claridad y mejora la localización del contenido.
- **Cajas y separaciones:** sin ellas la pantalla se vuelve confusa, no se puede fijar la mirada en lo que se busca y los elementos se confunden unos con otros.
- **El responsable también ve las sesiones**, aunque eso cambiaba FR-2 del PRD: el histórico de peticiones anteriores de la misma sesión le da contexto para decidir sobre una petición concreta.
- **Pidió las maquetas de Servidores y Ajustes** para completar la visión y comprobar que las pantallas que no se habían maquetado al principio eran coherentes con el resto. También quería verificar que la información que muestran es suficiente y necesaria.

**Commits:** `b0c7135` permite al responsable consultar las sesiones (PRD); `eb7b165` especificación de UX del panel, en la rama `docs/ux-panel`.

### 2026-11-28 · Sesión 5: arquitectura con BMAD

**Qué se hizo:** con `bmad-architecture`, en modo guiado y partiendo del PRD, la UX y la prueba de concepto, el documento de arquitectura (*spine*) con 19 decisiones (AD-1 a AD-19). Las principales:
- servicios distribuidos (gateway, api, supervisor y panel) sobre PostgreSQL con un único servicio escritor por tabla;
- Redis como aviso entre procesos;
- espera de la llamada retenida con progreso cada 10 s;
- sesión con un identificador emitido por la gateway;
- biblioteca de dominio compartida;
- tres canales de autenticación;
- aislamiento por redes de Docker.

Aparte, el modelo de datos (`docs/modelo-datos.md`) y el contrato de la API (`docs/api.md`). Las versiones del stack se comprobaron en la web: .NET 10 LTS, SDK de MCP 2.4.0, PostgreSQL 18, Redis 8.12, React 19 y Vite 8.

Cinco subagentes revisaron el resultado y encontraron, entre otros, un doble reenvío posible de una llamada destructiva, aprobaciones fuera de plazo y rutas internas expuestas; todo se corrigió. También encontraron que la revisión 2026-07-28 de MCP elimina `Mcp-Session-Id`, y la decisión de sesión se rehízo. El anexo del PRD y la UX remiten ahora a esas decisiones.

**Herramienta y modelos:** Claude Code (CLI) en WSL con BMAD 6.12.4.
- Claude Opus 5.5 en la sesión (126 respuestas) y en seis subagentes (154): la verificación de versiones y del SDK de MCP, el contraste con el PRD y con la UX, la revisión con la lista de BMAD, la verificación de tecnologías y el ataque adversarial.
- Claude Haiku 5.5 en el subagente que leyó el changelog de MCP (7 respuestas).

**Prompts clave:**

1. «B. quiero módulos distibuidos, searación clara de responsabilidades. Si se necesita alta disponibilidad, que en un servicio de estas características me parece oportuno, no quiero rehacer todo el sistema.» → Se descartó el monolito modular. Salieron AD-1 (servicios separados, sin estado de negocio en memoria) y AD-2 (PostgreSQL manda y Redis solo avisa), además de la regla de que nada puede impedir tener varias réplicas.
2. «Redis. El supervisor como servicio» → Redis para los avisos y como backplane de SignalR, y el supervisor como servicio HTTP sin estado (AD-8).
3. «El modo con estado es mas seguro, estable y sencillo. Pero el stateless favorece la alta disponibilidad, acualizaciones de la plataforma sin interrupciones. Necesito mas argumentos para convencerme.» → Análisis de los dos modos, con la regla de que un único componente resuelve a qué sesión pertenece cada llamada. Esa regla permitió rehacer AD-6 sin tocar nada más cuando la revisión encontró que MCP había retirado las sesiones.
4. «con biblioteca. pregunta 7 un único servicio que escribe en cada tabla, la pasarela como dueña de servidores y credenciales, y la credencial cifrada.» → AD-3 (un escritor por tabla), AD-9 (`Holdpoint.Domain`) y AD-10 (credenciales solo en la gateway, cifradas).
5. «Todo en ingles menos los comentarios y los documentos de especificacion. […] Los documentos de especificacion utilizan ingles, para las palabras clave que lee e interpreta el modelo. Los textos explicativos en español. Los logs tiene que ser persistentes» → AD-16, con la tabla de equivalencias entre el glosario y el código, y logs en ficheros rotados en un volumen.

**Criterio humano:**

- **Modo guiado en lugar del rápido:** quiere tener control sobre lo que se va a desarrollar. Cerrar las decisiones de forma consciente evita sorpresas en fases más avanzadas, donde corregir es mucho más caro.
- **Servicios distribuidos en lugar del monolito modular:** separación clara de responsabilidades. Si hace falta alta disponibilidad, que en un servicio así le parece oportuna, no quiere rehacer todo el sistema.
- **Redis en lugar de `LISTEN/NOTIFY` de PostgreSQL:** es coherente con prepararse para la evolución probable del producto. Para él, MVP no significa hacer ahora lo mínimo y rehacerlo después, sino un funcionamiento mínimo usable y funcional. Dejar mal los cimientos cuando sabes que los vas a cambiar acumula lastre y parches hasta replantearse empezar de cero. Mejor una base escalable, y cambiar lo de encima cuando haga falta.
- **Supervisor como servicio propio:** encaja mejor en una infraestructura distribuida con transacciones que cruzan varios componentes. El revisor es una pieza intercambiable: ahora un LLM local, luego uno de suscripción, o eliminarlo si no aporta.
- **Modo con estado, después cambiado a identificador propio:** pidió más argumentos antes de decidir. Eligió el modo con estado y, cuando la revisión demostró que MCP 2026-07-28 elimina `Mcp-Session-Id`, eligió la opción sin estado con identificador emitido por la gateway, con el modo con estado como contingencia.
- **Código en inglés y especificaciones con palabras clave en inglés:** se está acostumbrado a leer código en inglés, y es un proyecto de código abierto que debe ser amigable para cualquier cultura. La especificación no puede ser confusa para el propio agente. En comentarios y documentación gana la comprensión lectora del equipo: si ya no escribimos el código y nos equivocamos al leer la documentación por la frontera idiomática, sería la torre de Babel.
- **Logs persistentes:** para la auditoría y el mantenimiento. La trazabilidad es esencial; ante cualquier error, el log es el primer hilo del que tirar, y un desarrollador sin logs está desnudo.
- **El servidor de ejemplo no se precarga:** se registra en la demo, que es justo el primer recorrido (UJ-1).
- **Persistencia de PostgreSQL:** preguntó cómo sobrevive la base de datos a la parada del contenedor y pidió añadir al documento la advertencia sobre `down -v` y la copia con `pg_dump`.

**Commits:** `fdbbad3` arquitectura, modelo de datos y API; `84630ac` el PRD y la UX remiten a las decisiones de arquitectura, en la rama `docs/arquitectura`.

### 2026-11-28 · Revisión de coherencia antes de las historias

**Qué se hizo:** una sesión propia, en la rama `docs/revision-coherencia`, para revisar y alinear todo lo documentado antes de generar las épicas e historias.

- **Revisión inicial y correcciones del modelo:**
  - nombres de las herramientas en inglés;
  - recarga de la Bandeja cada 15 s;
  - épica 0 de esqueleto;
  - modelo de datos con todas las columnas, restricciones e índices;
  - claves foráneas con el nombre de la tabla;
  - enumerados numéricos con una sola definición en `Holdpoint.Domain`;
  - errores con `code`/`codeDesc` y `reason`/`reasonDesc`;
  - intercalación sin mayúsculas ni acentos en `servers.name`, y UTF8 con orden ICU;
  - qué hace la gateway con cada método MCP.
- **Arquitectura:** cinco decisiones nuevas:
  - AD-20, el código genera el contrato OpenAPI;
  - AD-21, la api pasa a ser el BFF del panel, en capas;
  - AD-22, todo el SQL en `db/`, con Dapper y DbUp, sin EF Core;
  - AD-23, panel por componentes reutilizables con Storybook;
  - AD-24, protección de secretos en cuatro capas.
- **Proceso:** TDD obligatorio impuesto a `bmad-build`; tres endpoints en OpenAPI; maquetas de Entrar y Sesiones con `bmad-ux`, y capturas de las ocho pantallas para el README.
- **Segunda revisión.** Cuatro subagentes revisaron en paralelo producto, PRD frente a UX, arquitectura y datos con API, y encontraron unos 70 huecos. Francisco decidió los ocho que eran suyos y el resto se corrigió en cinco bloques. Para terminar, una mesa de los cinco agentes de BMAD (party mode), con la regla de calendario y alcance y sin añadir capacidades, propuso siete correcciones de viabilidad, que se aplicaron.

**Herramienta y modelos:** Claude Code (CLI) en WSL con BMAD 6.12.4 (`bmad-customize`, `bmad-ux`, `bmad-party-mode`) y gitleaks.
- Claude Opus 5.5 en la sesión (616 respuestas) y en seis subagentes (197): los cuatro revisores y los dos editores de los bloques de datos y de UX.
- Claude Sonnet 5.5 en el subagente que generó las maquetas de Entrar y Sesiones (15 respuestas).

**Prompts clave:**

1. «los valores definidos para una columna, enumerdos, debenser numero con valor declarado de cada numero» → enumerados `smallint` desde 1 con su tabla de valores. Siguiente prompt: «lo enumerados pasan al API. en la biblioteca de domino se incorporan los enumerados […] Todos comparten la misma definición y conocen su significado» → una sola definición en `Holdpoint.Domain` y un `enums.ts` generado para el panel (AD-9).
2. «quiero Separar todas las SQL del código. deben tener una parte propia, donde poder consultarlas y revisarlas sin ir a buscarlas por el código» → AD-22: `db/migrations` con DbUp y `db/queries` con Dapper, y EF Core fuera.
3. «queiro que las pruebas las genere una subagente aislado del contexto. Quiero una prueba por cada criterio de aceptación. COn el ciclo completo de TDD […]» → personalización de `bmad-build` y `bmad-build-auto` con las fases Red y Green-Refactor y la comprobación por hashes.
4. «haz otra revision deoherencia. busca huecos he incoherencias. Antes de generar las stories todo tiene que estar lo mas alienado posible […]» → cuatro revisores en paralelo, unos 70 hallazgos y cinco bloques de corrección.
5. «pidele a BMAD que haga un party mode de revision de coherencia […] que no intenten añadir nuevas capabilities ni aumentar el esfuerzo […]» → siete correcciones de viabilidad, entre ellas secuenciar la épica 0 y fijar el corte de la entrega 2.

**Criterio humano:**

- **Claves foráneas con el nombre de la tabla:** es más claro y simplifica mucho aplicar scripts sobre el modelo de datos; son totalmente reconocibles y manipulables.
- **Enumerados numéricos:** los números son deterministas, sin mayúsculas, minúsculas, acentos ni idioma. Además son más fáciles para aplicar filtros y más eficientes en índices y búsquedas.
- **Errores con código numérico y descripción:** un proceso automático distingue el código sin posibilidad de fallo; la descripción puede cambiar, el código se mantiene.
- **El código como fuente de verdad del OpenAPI:** es más fiable. El contrato sale del código: no miente si difiere, no engaña ni se desfasa.
- **BFF en capas:** orden, separación y legibilidad. Dividir responsabilidades; las capas hay que mantenerlas, pero con agentes mantenerlas es barato.
- **El SQL fuera del código:** el SQL directo es más eficiente y más transparente: sabes exactamente lo que hace, sin una capa de conversión que cambia cosas y provoca errores invisibles. Sacarlo del código ayuda a controlarlo, revisarlo y refactorizarlo, y aligera mucho una migración a otro motor.
- **Panel por componentes con catálogo:** obliga a reutilizar sin reinventar. Es como centralizar código: se cambia en uno y el efecto llega a todos.
- **Pruebas de un subagente aislado:** para que no se vean afectadas por la implementación. Si el subagente ve la implementación, crea pruebas que la confirman. Se quiere probar el «qué» (los criterios de aceptación), no el «cómo».
- **Secretos con gitleaks obligatorio:** la fuga de secretos es un error de seguridad gravísimo, y en desarrollo es habitual dejar claves olvidadas. El primer enemigo de la seguridad es la vagancia y la desidia; hay que bloquearlo o se vuelve un caos. Aquí la disciplina no es negociable.
- **Mesa de agentes de BMAD:** los agentes de BMAD generaron los documentos de partida y son los que los van a implementar. Su visión es necesaria para que las fases siguientes vayan lo más suaves posible.
- **Maquetas que faltaban hechas por BMAD y no a mano:** así se garantiza la coherencia con el resto de la UX.
- **Issues según la plantilla del README:** épica, historia y un ticket por capa (backend, frontend, bd), porque hay que seguir el README de la entrega.
- **Otras correcciones de Francisco:** pidió ver los índices y los valores por defecto, que no encontraba; quitar los punto y coma del diagrama Mermaid; y dejar en líneas futuras, en lugar de construirla, la política propuesta configurable.

**Commits:** 26 en la rama `docs/revision-coherencia`, del `9052da9` al `456fa1d`. Entre ellos: `f319971` y `422c167` modelo de datos y API; `8b2d7fc` OpenAPI; `47b8e8c`, `8da569c`, `0812be3`, `35b0c9b` y `d6b3ee7` AD-20 a AD-24; `222a6bc` y `1f3a4b0` TDD en BMAD; `8e9e6c4` protección de secretos; `b09da2c` maquetas; `8d8ee5a`, `06d7fcb`, `4acf51c` y `fe70d4f` los bloques de la segunda revisión; `456fa1d` la mesa de BMAD.

### 2026-11-30 · Revisión de coherencia y readiness antes de las épicas

**Qué se hizo:** una última revisión antes de generar las épicas e historias con BMAD (sesión 6), en una sesión nueva y en la rama `docs/coherencia-readiness`.

- **Antes de la sesión.** En la sesión anterior se parcheó la búsqueda de documentos de `bmad-create-epics-and-stories` desde `_bmad/custom/` y se corrigieron trece contradicciones de la revisión final. Al cerrarla, Francisco pidió el prompt para esta revisión.
- **Revisión.** Cuatro subagentes aislados revisaron en paralelo y sin las conclusiones de la sesión: producto con épicas y calendario, datos con API, UX con maquetas, y arquitectura con el arnés. Cada hallazgo se comprobó contra el texto antes de dárselo a Francisco, y se descartó uno que no se pudo confirmar.
- **Lista consolidada.** Separó dieciséis decisiones de Francisco (D1 a D16) de las correcciones obvias, con fichero y línea. Las que bloqueaban las historias eran estas:
  - FR-21 estaba en la épica 5, pero lo necesitan la 1 y la 3;
  - la épica 3 no tenía veredicto sin el supervisor de la épica 4;
  - la CI quedaba fuera del corte de la entrega 2;
  - la clave AES no podía cumplir la regla de los valores `prueba-` de gitleaks.
- **Correcciones.** Se aplicaron en cinco bloques: PRD y plan; arquitectura; datos y API; UX y maquetas (con las capturas regeneradas); y arnés. En el arnés, el hook de Claude Code no bloqueaba los commits que se saltan los hooks de git; ahora sí, y la regla se comprobó con 13 casos.

**Herramienta y modelos:** Claude Code (CLI) en WSL, con `gh` para comprobar etiquetas e hitos y Chromium sin interfaz para las capturas.
- Claude Opus 5.5 en la sesión (131 respuestas) y en los cuatro subagentes revisores (114).

**Prompts clave:**

1. «voy a hacer una nueva revision en una nueva sesion. dame el prompt» → el prompt de la revisión de readiness, con los documentos, los cinco objetivos y las reglas de trabajo (solo leer hasta aprobar, subagentes aislados, lista por gravedad).
2. «Revisión de coherencia y de readiness de Holdpoint antes de generar las épicas e historias con BMAD (sesión 6). […] No propongas capacidades nuevas ni más esfuerzo: solo pulir lo que ya está definido. […]» → cuatro revisores en paralelo y una lista consolidada con dieciséis decisiones y las correcciones obvias.
3. «D9 : para las respuestas HTTP que no sean de exito, poner un code único, HTTP error y en el desc especificar el código http devuelto […] Aplica las obvias» → `ErrorCode` 21 `server_http_error`, con el código HTTP en el texto al agente, y los cinco bloques de corrección.

**Criterio humano:**

- **Aprobó quince de las dieciséis decisiones tal como venían:** entre ellas, FR-21 a la épica 3, el veredicto «no disponible» hasta la épica 4, la clave derivada con SHA-256, el hito y la etiqueta de los Issues, y que una política manual siga manual en el MVP.
- **Errores HTTP del servidor con su propio código (D9):** para distinguir las causas. Un error HTTP no es lo mismo que no llegar al servidor.

**Commits:** en la rama `docs/coherencia-readiness`: `6272d52` PRD, plan y CLAUDE.md; `09cca4e` arquitectura; `65d146f` datos y API; `b1c8226` UX y maquetas; `38bd18c` arnés. De la sesión anterior: `89d8bf8` parche de create-epics y `2bfe4c2` las trece contradicciones.

### 2026-11-30 · Tipos de issue y paleta de tokens

**Qué se hizo:** dos ajustes de preparación antes de la sesión 6, en la misma sesión que la revisión de readiness.
- **GitHub:**
  - se creó en la cuenta el tipo de issue `Ticket` y el campo de issue «Capa» (Backend, Frontend o BD), fijado a ese tipo;
  - las épicas son `Feature`, las historias `Task` y los fallos `Bug`;
  - «Capa» se añadió al Project «Holdpoint»;
  - se borraron las etiquetas que sobraban (`backend`, `frontend`, `bd`, `bug` y `enhancement`);
  - el Issue #1 pasó a `Task`;
  - CLAUDE.md recoge la equivalencia entre los estados de BMAD y la columna `Status` del tablero.
- **UI:** los tokens tenían dos capas (semánticos y de componente). Se añadió una paleta de primitivos con cinco familias del 50 al 950, generada en OKLCH con los colores en uso como anclas, sin cambiar el contraste comprobado. AD-23 fija cómo pasan a `tokens.css` la paleta, los semánticos y el modo oscuro.

**Herramienta y modelos:** Claude Code (CLI) con `gh` y la API GraphQL de GitHub (tipos y campos de issue, Project), para lo que hubo que ampliar los permisos del token. Claude Opus 5.5 (123 respuestas).

**Prompts clave:**

1. «mejor que crear etiquetas para tipar los issues, ¿por que no crear nuevos tipos de issues? con los campos que naturalmente necesiten» → tipos `Feature`, `Task`, `Ticket` y `Bug`, con el campo «Capa» en los tickets.
2. «quita la setiquetas que sobran. Revisa la estructura de los issues, que los campos encajen en nuestras necesidades» → revisión nivel a nivel, el campo «Capa» en el Project y cuatro ajustes, aplicados con «haz los cuatro».
3. «sí, añádela. y añade una capa de primitivos. Quiero una paleta sobre la que escoger no inventar valores para cada semantica» → paleta `palette` en DESIGN.md y la regla de `tokens.css` en AD-23.

**Criterio humano:**

- **Tipos de issue en lugar de etiquetas:** el tipo y la capa son datos estructurados, que no se escriben mal y se filtran en el Project, y además es lo que GitHub ya ofrece para tipar issues, en lugar de imitarlo con etiquetas.
- **Corrección a Claude:** Claude dijo primero que los tipos de issue solo existen en las organizaciones; Francisco le señaló que el repo ya tenía `Feature`, `Task` y `Bug`, y se comprobó por la API.
- **Paleta de primitivos:** para escoger de una paleta y no inventar un valor para cada color semántico.

**Commits:** `575faea` tipos de issue y campo «Capa»; `d824256` equivalencia de estados con el tablero; `9940142` paleta de primitivos.

### 2026-11-30 · Sesión 6: épicas, historias y tickets

**Qué se hizo:**
- **Épicas e historias** con `bmad-create-epics-and-stories`, por el camino más ligero (sin elicitación avanzada ni party mode). Salen 6 épicas con el reparto del PRD (§7.1) y 25 historias verticales, cada una con su hito, FR, AD y capas. Tienen 194 criterios de aceptación en Given/When/Then, uno por cada consecuencia de su FR, porque cada criterio será una prueba. La validación final de BMAD encontró tres dependencias hacia delante y se corrigieron.
- **Comprobación de readiness** con `bmad-sprint-planning`. Primero dio «CONCERNS» con un conflicto: la prueba de contrato del OpenAPI llega con el primer endpoint (el login), y habría borrado el objetivo escrito a mano de tres endpoints que se implementan en historias posteriores. Se resolvió guardando ese objetivo en `docs/openapi-objetivo.yaml`, que citan las historias 1.1, 3.5 y 5.2. Además, se añadieron criterios para cuatro prácticas de la arquitectura que ninguna historia recogía: logs, catálogo SQL de la gateway, integración en CI y orden de arranque. Con eso quedó en «PASS».
- **Código de error nuevo:** `server_credential_rejected` (22), para cuando el servidor rechaza la credencial en el alta o la relectura. Se retiró el motivo `unauthorized` y se renumeraron los siguientes, porque aún no hay código.
- **Issues en GitHub:** 77 en total (6 `Feature`, 25 `Task` y 46 `Ticket`), con sus sub-issues, el campo «Capa», los hitos «Entrega 2» (28) y «Entrega final» (49), y todos en Todo en el Project. Se creó primero la épica 1 a mano y se revisó. Al prepararla salió otro problema de orden: la clasificación de las herramientas pasó de la historia 1.2 a la 1.1, porque la 1.1 ya la guarda. El resto lo redactaron dos subagentes con Sonnet y lo creó un script con la API GraphQL, que es idempotente. Al final se comprobaron por la API el tipo, el padre, la capa, el hito y el estado de cada Issue.

**Herramienta y modelos:** Claude Code (CLI) con las skills de BMAD, `gh` y la API GraphQL de GitHub (`createIssue` con tipo, hito, padre y campo de issue en una sola llamada, comprobado antes con introspección). Claude Opus 5.5 (125 respuestas) y dos subagentes con Claude Sonnet 5.5 (41 respuestas) para redactar los tickets.

**Prompts clave:**

1. «Sesión 6 de Holdpoint: épicas e historias con BMAD, comprobación de readiness e Issues en GitHub. […] Criterios de aceptación comprobables, uno por cada consecuencia de su FR, porque cada uno será una prueba […] PARA aquí: enséñame el resumen de épicas e historias […]» → `epics.md` con las 6 épicas y las 25 historias, y una parada en cada paso para decidir.
2. «1. codigo de error propio. ¿porque necesitamos proteger la red interna?» → código `server_credential_rejected` y una explicación del riesgo de SSRF en el alta de servidores.
3. «sí, opción a) y los criterios de 2 a 5» → `docs/openapi-objetivo.yaml` y los criterios nuevos que dejaron la readiness en «PASS».
4. «sí, adelante con la épica 1» y «sí, adelante con el resto» → la épica 1 creada y revisada a mano, y las otras cinco por el mismo script.

**Criterio humano:**

- **Código de error propio para la credencial rechazada:** no es un fallo de conexión, así que no debe ir con `server_unreachable`.
- **Descartado proteger la red interna en el alta de servidores** (SSRF): «si el admin registra un mcp local, tendrá sus razones». Ni siquiera va a líneas futuras.
- **Objetivo del OpenAPI aparte** (opción a), en lugar de retrasar la prueba de contrato hasta la última historia.
- **Dos revisiones antes de crear nada:** el resumen de épicas e historias, y la épica 1 completa en GitHub.

**Commits:** `030e325` código de error de credencial rechazada; `cb76d1a` épicas e historias; `c2d99d4` huecos de la readiness; `52864ea` clasificación en la historia 1.1.

### 2026-11-30 y 12-01 · Ajustes tras la sesión 6: reglas de LIDR, ramas y pull requests

**Qué se hizo:**
- **Cierre de BMAD:** el script que creó los Issues pasó a `.claude/scripts/crear-issues.py`, con su registro `issues-state.json` para no duplicar nada. Se generó el `sprint-status.yaml` con `bmad-sprint-planning`, que faltaba porque la comprobación de readiness no lo crea, y se consultó el estado del sprint: 25 historias en `backlog`, sin riesgos. Se comprobó con el catálogo de BMAD que no queda ningún paso obligatorio de planificación: el siguiente es `bmad-build`, en la entrega 2.
- **Huecos de la plantilla:** se llenaron 9 de los 11 huecos «Prompt N» con prompts textuales de los registros, y la sección 7 quedó con una nota.
- **Reglas de LIDR:** Francisco pasó las lecciones 1 y 2 del proyecto final en PDF. Se leyeron enteras, se guardó un resumen en la memoria de Claude Code y se contrastaron con el proyecto. Salieron tres diferencias:
  - la rama final debe ser `final-project-<iniciales>`, sin `feature/`, y los hooks no la admitían;
  - la lección pide `.env.example` con las variables vacías, y el proyecto usa valores `prueba-`;
  - la prueba del modelo real del supervisor es manual.
- **Ramas de entrega:** los hooks admiten `final-project-*`, y las iniciales pasan de `fp` a `fpg`.
- **Pull requests:** desde la entrega 2, cada historia entra en `main` con una pull request interna; la entrega sigue siendo rama más Typeform. En el repositorio solo se permite fusionar con commit de merge, y la rama se borra al fusionar.

**Herramienta y modelos:** Claude Code (CLI), con lectura de PDF, `bmad-sprint-planning`, `bmad-help` y `gh api` para la configuración del repositorio. Claude Opus 5.5 (144 respuestas).

**Prompts clave:**

1. «bmad no ha creado el sprint-status.yaml» → generado con el script de `bmad-sprint-planning` y validado.
2. «hay huecos en el fichero prompts.md ¿no tenemos suficiente material?» → 9 huecos llenados con prompts reales de las sesiones anteriores.
3. «que dicen las normas del proyecto ¿deberiamos tener pull requests?» → análisis de la regla, que chocaba con la sección 7 de la plantilla, y la propuesta de PR internas.
4. «los tienes en @[carpeta local con los PDF]» → lectura de las lecciones de LIDR y contraste con el proyecto.
5. «sí, arregla el hook y PR internas desde la entrega 2» y «impónlo en el repositorio» → hook, CLAUDE.md y configuración de fusión en GitHub.

**Criterio humano:**

- **Corrección a Claude:** el `sprint-status.yaml` no se había generado, porque Claude ejecutó solo la comprobación de readiness; Francisco lo detectó.
- **Iniciales `fpg`:** es la regla de LIDR, que pide las iniciales del nombre y los dos apellidos.
- **Pull requests internas desde la entrega 2:** porque la sección 7 de la plantilla pide documentar tres, y la prohibición solo tenía sentido para no abrirlas contra el repo de LIDR; y porque así cada historia con código se revisa como un diff antes de entrar en `main`.
- **Solo commit de merge, impuesto en el repositorio:** conserva los commits en rojo y en verde del TDD de cada historia, que es lo que se evalúa, y una regla escrita en CLAUDE.md se puede olvidar, mientras que la configuración del repositorio la hace cumplir.

**Commits:** `2235e77` script de Issues; `e7be73b` `sprint-status.yaml`; `ba4c5c1` huecos de la plantilla; `049d86a` rama final y pull requests internas; `38d7eb8` iniciales `fpg`.

### 2026-12-01 · Sesión 7: README de la entrega 1

**Qué se hizo:**
- **Plan del README** sección a sección: de qué artefacto sale cada una, qué se resume y qué se enlaza, con una parada para el visto bueno. Se releyó la lección 1 («Entrega 1» y «Proceso de Feedback»): pide también el stack tecnológico, que la plantilla no tiene, y va en la sección 2.2.
- **README redactado en cuatro bloques**, con un commit cada uno y una revisión de Francisco tras cada bloque. La ficha y la descripción, con una tabla de qué introduce cada usuario y qué le devuelve el sistema. La 1.4 pasa a ser una guía de despliegue con Docker Compose. Los diagramas mermaid de componentes, de la llamada retenida y de despliegue, con el patrón, sus beneficios y sus sacrificios. El modelo de datos con PK, FK, tipos y restricciones. Los tres endpoints del OpenAPI objetivo con ejemplos. Tres historias (1.1, 3.5 y 5.2), una por endpoint, y los tres tickets de la historia 1.1 (BD, Backend y Frontend), copiados tal cual de `epics.md` y de los Issues por un script.
- **Dos hallazgos al escribir la 1.4**, decididos por Francisco: la cookie `Secure` impide entrar en el panel por HTTP desde otra máquina (queda como limitación conocida), y los valores `prueba-` del `.env.example` son públicos (el README avisa de cambiarlos antes de abrir los puertos).
- **Un hueco en las pruebas:** el E2E de la historia 3.8 aprueba por la API, y ninguna prueba automática recorre el panel en un navegador. Se corrigió la frase de la 2.6 y se decidió añadir Playwright después de la entrega 1.
- **Repaso de coherencia** con un subagente aislado de Opus que solo leía el README, los artefactos, los Issues y la lección 1, sin las conclusiones de la sesión. Dio 🟡, sin bloqueantes, con 5 hallazgos importantes y 8 menores. Se corrigieron en el README (recuentos, plan por entregas y orden de recorte, servicios del compose por entrega), en este fichero (texto guía, prompts clave, títulos e índice) y en tres documentos que se habían quedado atrás: la SM-1 del PRD, la transición de AD-20 y un error de `/internal/servers` en `docs/api.md`.

**Herramienta y modelos:** Claude Code (CLI), con `gh`, `curl` para comprobar las URLs, un script propio que comprueba los enlaces y las anclas con el formato de GitHub, el script de capturas de la UX y `pypdf` para leer la lección. Claude Opus 5.5 (140 respuestas, más 25 al cierre de la sesión anterior para preparar el prompt de esta) y un subagente revisor con Claude Opus 5.5 (75 respuestas).

**Prompts clave:**

1. «Sesión 7 de Holdpoint: README de la entrega 1 y repaso final de coherencia. […] Regla del README: resume y enlaza los artefactos de BMAD y de docs/, no los copia enteros. […] PARA aquí y espera mi visto bueno.» → plan sección a sección y redacción por bloques, con una parada en cada uno.
2. «1.4 Aunque sea un docker compose local, habrá que desplegarlo. instalar dockers con compose, genenerar el contenedor a partir de la imagen. abrir los puetos para el acceso desde la red, etc» → guía de despliegue en siete pasos y los dos hallazgos de seguridad al abrir los puertos.
3. «esoera como que la tabla con las 22 historias? eso se pide? se te ha ocurrido a ti?» → Claude reconoce que la idea era suya y no la pide la plantilla, y se quita.
4. «mecorrigelo. me gustaria hacer pruebas con playwright. pero hacer una carreccion de alcance ahora ... ¿es tarde?» → frase de la 2.6 corregida y el E2E de navegador aplazado a después de la entrega 1, guardado en la memoria del proyecto.
5. «Sí, adelante con todo, también el punto 3» → correcciones del repaso, también en el PRD, la arquitectura y `docs/api.md`, que Claude solo tocó con este permiso.

**Criterio humano:**

- **Despliegue real en la 1.4:** que se pueda instalar. Quien lo evalúe o lo use tiene que poder desplegarlo de verdad, no solo arrancarlo en la máquina del desarrollador.
- **Fuera la tabla con todas las historias:** la había añadido la IA por su cuenta, y Francisco quiso saber si era un requisito antes de aceptarla. No lo era.
- **Regeneración de capturas rechazada la primera vez:** antes quería aclarar lo de la tabla, no que la IA siguiera avanzando.
- **Playwright, pero después de la entrega 1:** para probar como un usuario, porque el responsable aprueba desde el panel y el E2E por API no lo recorre. Se deja para después porque no afecta a la entrega 2 y las fechas mandan.
- **Recomendaciones aceptadas:** limitación conocida para la cookie `Secure` y aviso de cambiar los valores `prueba-` antes de abrir los puertos.
- **Corrección a Claude:** el README decía 22 historias y 47 tickets; eran 25 y 46. Lo encontró el revisor aislado, no la sesión que lo escribió.

**Commits:** `ea0ae7f` ficha y descripción; `35ba781` arquitectura; `5cf1c68` modelo de datos y API; `fd07e36` historias, tickets y pull requests; `0cca1a5` el E2E aprueba por la API; `5fecf9a` recuentos y plan por entregas; `0fd560f` SM-1, AD-20 y API interna alineadas.

---

### 2026-12-02 · Entrega 1: comprobación final y rama de entrega

**Qué se hizo:**
- **Prompt de la sesión preparado al cierre de la sesión 7**, con los pasos en orden y paradas para revisar.
- **Comprobación previa, solo de lectura:** `main` limpio e igual a `origin/main`, sin código seguido por git (la carpeta `poc/` del disco solo tenía restos de compilación que git no sigue), y el checklist de la entrega 1 cumplido punto por punto, cada uno con el sitio donde se comprobó. Se comprobaron también los enlaces de README.md y Prompts.md: 115 relativos con sus anclas, las URL externas y los siete Issues enlazados. No había ninguno roto ni ningún error de contenido.
- **Cierre en la rama `docs/cierre-entrega-1`:** checklist del plan marcado y esta entrada del registro. Después se crean la rama de entrega `feature/entrega-1-fpg` desde `main` y el Typeform, que envía Francisco.

**Herramienta y modelos:** Claude Code (CLI), con `git`, `gh`, `curl` y un script de un solo uso que comprueba los enlaces y las anclas con el formato de GitHub. Claude Opus 5.5 (51 respuestas al cierre de la sesión 7, entre el push, la limpieza de ramas y el prompt de esta sesión, y unas 40 en esta). El prompt proponía Sonnet porque la sesión es mecánica, pero se trabajó con Opus, que era el modelo abierto.

**Prompts clave:**

1. «Sesión 8 de Holdpoint: entrega 1 (rama de entrega y Typeform). […] No cambies contenido salvo que aparezca un error claro; si lo encuentras, dímelo antes de tocarlo. […] PARA aquí y dame el resultado.» → comprobación previa con el sitio de cada punto, sin cambios en los documentos.
2. «3. Crea la rama feature/entrega-1-fpg desde main, súbela a origin y comprueba que en GitHub tiene el mismo commit que main. […] No abras ninguna pull request.» → rama de entrega idéntica a `main`.
3. «sigue con el paso 2» → checklist marcado, registro de la IA, merge a `main` y push.

**Criterio humano:**

- **Documentación congelada:** en la última sesión antes de la entrega no se cambia contenido. Si aparece un error claro, la IA lo señala y Francisco decide antes de tocar nada.
- **Una parada tras la comprobación:** la rama de entrega no se crea hasta que Francisco ha revisado el resultado de la comprobación previa.
- **Sin pull request:** la entrega es una rama más el Typeform, como dice la lección 1. El Typeform lo envía Francisco, no la IA.
- **Las fechas mandan:** si algo se complica, se recorta, nunca la fecha.

**Commits:** `d8db612` registro de la IA de la sesión 7 en el README (con su merge `28f5b7f`); y el commit de cierre de la entrega 1 de esta rama.


### 2026-12-02 y 12-12 · Typeform de la entrega 1 y arranque de la implementación

**Qué se hizo:**
- **Texto del Typeform (2 dic, después del último registro):** la IA propuso «Qué he hecho» y «Qué falta o mejoraría». Francisco lo corrigió: más revisión humana de lo que genera la IA, el arnés en una sola línea y un tono más personal en todo el texto.
- **Estado del proyecto (12 dic):** se repasó el estado con el repo, `sprint-status.yaml`, los 77 Issues y las herramientas locales. La planificación está completa, pero faltaban tres cosas: fusionar la prueba de concepto, poner `CLAUDE.md` al día y aplicar el cambio de Playwright pendiente. En la máquina faltan el SDK de .NET 10 y la integración de Docker con WSL.
- **Prueba de concepto en `main`:** `poc/pasarela` fusionada con `--no-ff`, sin conflictos.
- **`CLAUDE.md` para la fase de código:** tabla de hitos de la entrega 2 y la final, una rama y una pull request interna por historia, `bmad-build` como flujo de implementación y el reparto de carpetas del Structural Seed.
- **Cambio de Playwright con `bmad-correct-course`, en modo batch:** propuesta en `sprint-change-proposal-2026-12-12.md`. Playwright para .NET en el mismo `tests/Holdpoint.E2E`, con localizadores por rol y nombre accesible; AC-6 y la capa Frontend en la historia 3.8; arquitectura, PRD (SM-1) y README alineados; #63 actualizado y ticket nuevo #79 con el script del arnés.

**Herramienta y modelos:** Claude Code (CLI) desde VS Code, con `git`, `gh` (REST y GraphQL), la API de NuGet para la versión de Playwright y `.claude/scripts/crear-issues.py` (primero en seco). Claude Opus 5.5: 81 respuestas en la parte del Typeform y unas 105 en el arranque.

**Prompts clave:**

1. «en que estado estamos con este proyecto. ¿estamos preparados para empezar la implementacion?» → diagnóstico con lo hecho, lo pendiente y lo que bloquea en local.
2. «sí, fusiona poc/pasarela y actualiza CLAUDE.md» → fusión de la prueba de concepto y `CLAUDE.md` para la fase de código.
3. «sí, sube main y prepara el correct-course de Playwright» → propuesta de cambio acotada a los cinco puntos acordados el 1 de diciembre, con tres ajustes derivados aparte.
4. «sí, apruébala con los tres ajustes derivados» → artefactos editados, #63 actualizado y #79 creado.
5. (Typeform) «en lo que faltaria. algo así como "una revisión mas exaustiva de la documentación generada por la IA, para evitar desvios y sobre trabajo"» → punto nuevo en «Qué falta o mejoraría».

**Criterio humano:**

- **Revisar más lo que genera la IA:** al implementar y al documentar, porque «la documentación puede ser demasiado densa y desmotiva la lectura».
- **Tono del Typeform:** el borrador sonaba demasiado formal, a documento técnico; Francisco pidió un texto más humano, como suyo.
- **La revisión adversarial, dentro del arnés:** no merecía una línea propia en el Typeform.
- **Ajustes fuera del alcance cerrado:** la IA separó tres cambios derivados (SM-1 del PRD, el stack y el recuento de tickets del README) y Francisco los aprobó por coherencia: sin ellos, los documentos se contradecían.
- **Pasos de uno en uno:** cada acción hacia fuera (push, Issues) se hizo después de que Francisco la aprobara.

**Commits:** `cd0439d` fusión de `poc/pasarela`; `c37f6d4` `CLAUDE.md` para la fase de implementación (merge `93c45f0`); `8601486` E2E de navegador con Playwright en la historia 3.8 (merge `2d275ab`).


### 2026-12-12 · Inicio de la épica 0

**Qué se hizo:**
- **Flujo de ramas por work item, definido por Francisco:** cada épica (`Feature`) en `epic/<n>-<slug>` desde `main`; cada historia (`Task`) en `task/<n>-<slug>` desde la rama de su épica; los tickets, sin rama, en la de su tarea. Cada rama vuelve a la que la originó, y todo lo que entra en `main` entra por pull request.
- **El flujo se hace cumplir en el arnés:** `convenciones.py` acepta `epic` y `task` y comprueba de qué rama parte cada una; los hooks `pre-commit` y el nuevo `pre-merge-commit` rechazan commits y merges en `main`; `CLAUDE.md` lo explica con una tabla. Se probaron diez casos del hook en una rama `chore/` y en un worktree de `main`. Entró por la primera pull request interna, la #80.
- **`main` protegida en GitHub:** pull request obligatoria también para la persona administradora, sin push forzado ni borrado.
- **Ramas de la épica 0 y de la historia 0.1:** `epic/14-base` y `task/15-validar-supuestos-ad-5-y-ad-6`, avanzadas hasta `main` tras fusionar la #80.
- **Historia 0.1 con `bmad-build`, hasta la spec aprobada:** un subagente compiló el contexto de la épica 0 (`epic-0-context.md`); la investigación encontró el SDK de .NET 10.0.404 en `~/.dotnet` y el modo `Stateless` en el SDK de MCP 2.4.0; la spec quedó en `ready-for-dev` tras resolver cuatro preguntas abiertas.

**Herramienta y modelos:** Claude Code (CLI) desde VS Code, con `git`, `gh` (pull requests y API de protección de ramas) y las skills `bmad-build` y `/registro-ia`. Claude Opus 5.5: 128 respuestas, más un subagente con Opus que compiló el contexto de la épica (18 respuestas). El modo automático de Claude Code bloqueó la fusión de la #80 hasta que Francisco la autorizó.

**Prompts clave:**

1. «Vamos a establecer el procedimiento de trabajo para las ramas del repositorio. La ramas se crearán según el work item con el que se este trabajando […] Los Tickets no tienen rama, se implementan en la rama de la tarea a la que pertenecen. […] Protege la rama `main` con estas 2 normas.» → flujo en el hook, `CLAUDE.md`, pull request #80 y protección de `main`.
2. «Crea ya la rama para la primera épica y la primera task, y situate en ella» → `epic/14-base` y `task/15-validar-supuestos-ad-5-y-ad-6`.
3. «empieza la historia 0.1 con bmad-build» → contexto de la épica 0 y spec de la validación de AD-5 y AD-6, con cuatro preguntas abiertas.
4. «aprobar y parar» → spec en `ready-for-dev`; la implementación queda para una sesión nueva.

**Criterio humano:**

- **Ramas por work item y `main` solo por pull request:** por trazabilidad (cada rama es un Issue y el historial refleja épica → tarea → ticket) y para que `main` esté siempre estable, con la pull request como único punto de entrada.
- **Decisiones de la spec de la 0.1:** el Claude Code que se valida lo maneja el agente con `tmux`; AC-1 se valida con Haiku y con Sonnet, porque pasar el identificador depende del modelo, y AC-2 a AC-4, que dependen del cliente, solo con Haiku; el servidor de prueba va en `docs/validaciones/ad5-ad6/`, junto al informe; y ruta `oneshot`, porque no hay código de producción.
- **Aprobar y parar:** la sesión ya era larga; la implementación rinde mejor en una sesión nueva, con el contexto limpio.
- **Fusión de la #80 autorizada a mano:** el modo automático la bloqueó y Francisco la permitió para ese comando concreto.

**Commits:** `d65a00f` flujo de ramas por épica y tarea (pull request #80, merge `7c2adad`); `20385aa` contexto de la épica 0 y spec de la historia 0.1 (en `task/15-validar-supuestos-ad-5-y-ad-6`).

---

### 2026-12-12 a 12-20 · Épica 0: la base

**Qué se hizo:**
- **Siete historias con `bmad-build`, cada una en su rama `task/` e integrada en `epic/14-base` con `--no-ff`:**
  - 0.1: validación de AD-5 y AD-6 con un Claude Code real.
  - 0.2: solución .NET 10, `Holdpoint.Domain` y la CI en Linux y Windows.
  - 0.3: arranque en un paso con PostgreSQL y las migraciones.
  - 0.4: el servidor de ejemplo, aislado detrás de la pasarela.
  - 0.5: entrar en el panel. Se hizo en tres specs: el bff con su cookie, el contrato OpenAPI generado al compilar y el panel React detrás de nginx.
  - 0.6: roles por endpoint en el bff y navegación por rol en el panel, en dos specs.
  - 0.7: la configuración de ejemplo de Claude Code en `deploy/claude-code/`.
- **El mismo ciclo en cada spec:**
  - un subagente aislado escribe las pruebas y las ve fallar, y sus hashes se guardan;
  - otro subagente implementa sin tocarlas;
  - el orquestador comprueba los hashes y ejecuta la suite;
  - revisión con cuatro capas: ciega, casos límite, huecos de verificación y secretos.
  - Las pruebas congeladas solo las cambió su autor, con el visto bueno de Francisco.
- **`/revision-adversarial` de la épica contra `main`:**
  - Un hallazgo importante: el panel se publicaba en todas las interfaces con las contraseñas `prueba-` públicas. Se arregló con su propia spec y dos humos nuevos: el panel solo en `127.0.0.1`, el README sin órdenes de cortafuegos y el despliegue en red como línea futura del PRD.
  - Los tres hallazgos menores fueron a `deferred-work.md`.
- **CI sin duplicar:** en cada push se compila, se prueba y se pasa gitleaks. Los humos van en `humo.yml` y solo se ejecutan en las pull requests hacia `main`. «Humo (Linux)» pasó a ser un check requerido en la protección de `main`.
- **Pull request [#81](https://github.com/FranciscoDeLaPuente/holdpoint/pull/81):** la épica entró en `main` con todos los checks en verde. Se cerraron el Issue #14 y sus historias y tickets.

**Herramienta y modelos:** Claude Code (CLI) desde VS Code. Se usaron `git`, `gh` (Issues, Project, pull requests, ejecuciones de la CI y la API de protección de ramas), Docker Desktop con la integración de WSL, `dotnet` y Node 24. Las skills fueron `bmad-build`, `/revision-adversarial` y `/registro-ia`. Respuestas por modelo en las cuatro sesiones:

| Modelo | Sesión principal | Subagentes (65 en total) |
| --- | --- | --- |
| Claude Opus 5.5 | 1.562 respuestas | 616 (revisión, compilación del contexto, revisión adversarial) |
| Claude Sonnet 5.5 | — | 439 (autores de pruebas, implementadores y la revisión de secretos) |
| Claude Haiku 5.5 | — | 11 (búsquedas) |

**Prompts clave:**

1. «implementa con BMAD la historia 0.2» (el mismo prompt para cada historia) → spec, pruebas de un autor aislado, implementación, revisión con cuatro capas y cierre de la historia con su Issue y el Project.
2. «divide en tres specs y empieza por el bff» → la historia 0.5 en tres specs, una por capa.
3. «Lanza la revisión adversarial de epic/14-base» → un hallazgo importante (el panel abierto a la red con secretos públicos) y tres menores.
4. «Opcion B. EL cambio supone una ampliación de alcance. Volviendo a la realidad, es un ejercicio no un producto de mercado.» → el MVP queda local y el despliegue en red pasa a línea futura del PRD.
5. «si, separalo. pero los test de humo, no van el en push de la epica, van en la PR. SI alguno falla, en el push de la epica es un hecho consumado. Se deb corregir antes de integrar» → `humo.yml` en las pull requests y «Humo (Linux)» requerido en `main`.

**Criterio humano:**

- **0.5 en tres specs, una por capa:** cerrar el bff y su contrato antes de construir el panel encima.
- **0.6 en dos specs, y 0.2 y 0.3 enteras:** la 0.6 medía unos 2.700 tokens y tocaba dos capas; la 0.3 era infraestructura de una sola pieza.
- **Acciones de GitHub con Node.js 24 (0.2):** Node.js 20 ya está obsoleto en GitHub, y era mejor no arrastrar avisos ni deuda desde el principio.
- **Panel solo en local (opción B):** primero planteó que «un MVP debe ser Producto => Produccion», porque no serviría de nada si solo se puede conectar desde la misma máquina. Luego eligió la opción B: abrirlo a la red es una ampliación de alcance, y el proyecto es un ejercicio, no un producto de mercado.
- **Humos en la pull request, no en el push:** si un humo falla en el push de la épica, ya es un hecho consumado; tiene que corregirse antes de integrar. Por eso el check es requerido.
- **Cambios en pruebas congeladas:** cada uno se le presentó a Francisco y él lo aprobó antes de que el autor de pruebas lo hiciera. Ejemplos: el login de la 0.5, al llegar la navegación de la 0.6, y los humos que la revisión encontró flojos.

**Commits:** `f363462` validación de AD-5 y AD-6; `66a2e8b` solución, dominio y CI; `3470858` arranque con PostgreSQL y migraciones; `8ca133e` servidor de ejemplo; `f11dfb7`, `faf4a28` y `264ce34` acceso al panel, contrato OpenAPI y panel; `7441399` y `fb4b54a` roles y navegación; `b6c02cf` configuración de ejemplo de Claude Code; `cf531bd` panel solo en localhost; `6e81e4b` y `aaadcff` humos en su propio workflow; `4040b85` merge de la pull request #81; `133e95a` cierre de la épica.

---

### 2026-12-20 a 12-25 · Cierre de la épica 0, revisión de la entrega 1, replanificación y spec 1.1.1

**Qué se hizo:**
- **Cierre de la épica 0** (pull request #82): estado de BMAD, Issues y Project cerrados, y su entrada en este registro.
- **Revisión de la entrega 1** (pull request #84): Claude Code leyó la revisión de LIDR y propuso los ajustes. Con `bmad-correct-course` se adelantó la épica 3 a la 2, se unificó el orden de recorte en el PRD, el README y `CLAUDE.md`, se renombró el porcentaje de llamadas retenidas y el ticket del alta de servidor se partió en dos: gateway (#5) y bff (#83).
- **Replanificación con las fechas finales de LIDR** (pull request #85): código funcional el 22 de enero y entrega final el 11 de febrero de 2027. Se aplicaron los pasos 3 a 5 del recorte (Storybook sin una historia por estado, la historia 5 en lista plana y la 2.2 fuera), y las historias 1.3, 3.6 y 3.7 pasaron al final de la cola de su épica (`sprint-change-proposal-2026-12-25.md`).
- **Historia 1.1, spec 1 de 3: BD y gateway** (`bmad-build` con TDD, mismo ciclo que en la épica 0). Incluyó la migración V003 con `servers` y `tools`, la clasificación de herramientas en `Holdpoint.Domain` y `Holdpoint.Gateway` con `POST /internal/servers`: clave de servicio, alta atómica, credencial cifrada con AES-GCM y errores ProblemDetails. La gateway se publica solo en `127.0.0.1`.
- **Motivo 8 (`unsupported_version`):** la sonda dejó de fijar la versión de MCP, que el SDK rechazaba como «no MCP», y ahora un servidor MCP sin versión común da su propio motivo, documentado en `docs/api.md`, el OpenAPI objetivo y `EXPERIENCE.md`.
- **Dos ramas del arnés con su pull request:** YamlDotNet 18.1.2, por una vulnerabilidad de severidad alta (#87), y todo lo público de `src/` documentado con comentarios XML y TSDoc, exigido al compilar con CS1591 como error y en el lint del panel (#88).

**Herramienta y modelos:** Claude Code (CLI) desde VS Code, con `gh`, Docker Desktop, `dotnet` y Node 24. Las skills fueron `bmad-correct-course`, `bmad-build` y `/registro-ia`. La sesión principal usó Claude Opus 5.5 en las tres sesiones (455 respuestas). Hubo 12 subagentes en la spec 1.1.1:
  - Claude Opus 5.5 (112 respuestas): las dos rondas de revisión con cuatro capas y la compilación del contexto de la épica 1.
  - Claude Sonnet 5.5 (173 respuestas): el autor de pruebas, el implementador y la documentación del código público.

**Prompts clave:**

1. «sí, adelanta la épica 3 y haz los ajustes de documentación» → `bmad-correct-course` con la nueva secuencia de épicas y los ajustes de la revisión de LIDR.
2. «he añadido en `entregas` un pdf con las nuevas fechas de entrega. TEnemos que revisar el plaining y las fechas. es posible que sea necesario hacer algún recorte» → la propuesta de cambio de sprint del 25 de diciembre, con los pasos 3 a 5 del recorte aplicados.
3. «sí, pártela por tickets: BD y gateway, bff, panel» → la historia 1.1 en tres specs.
4. «no podemos distinguir entre un NO servidor MCP y uno de distintaversion?» → la versión de MCP sin fijar y el motivo 8 (`unsupported_version`).
5. «hay que docuentar, en la forma estandar del lenguaje, todas los métodos, funcciones y elementos públicos del código. Además introduce comentario en el código en aquellas partes que sean complicadas de entender» → comentarios XML y TSDoc en todo lo público, exigidos al compilar.

**Criterio humano:**

- **Épica 3 antes que la 2:** por riesgo. La aprobación en tiempo real tiene más riesgo técnico (Redis, espera bloqueante, tiempo real) y conviene afrontarla pronto.
- **La 1.1 en tres specs:** el mismo criterio que en la 0.5. Cada capa se cierra con su contrato antes de construir la siguiente encima, y las specs tienen un tamaño manejable para el ciclo TDD.
- **Motivo 8:** decir «no es MCP» a un servidor MCP de otra versión engaña a quien lo da de alta, que tiene que saber qué arreglar. Además, fijar una versión dejaba fuera servidores MCP válidos, así que había que negociarla.
- **Documentar todo lo público:** el código lo genera la IA y lo revisa una persona. Documentarlo en la forma estándar del lenguaje permite leerlo y mantenerlo.
- **Humos en todas las pull requests:** Francisco preguntó si hacía falta pasarlos sea cual sea el código tocado. Se mantuvieron: «Humo (Linux)» es un check requerido, casi todo afecta a algún humo, y una lista de exclusiones se desincronizaría en silencio.
- **Pruebas congeladas:** el bucle de reintento del humo de AC-1 y los dos servidores falsos se corrigieron con su visto bueno.

**Commits:** `133e95a` cierre de la épica 0; `d836678` ajustes de la revisión de la entrega 1; `6f447c0` replanificación con las fechas finales; `4f51092` tablas de servidores y alta en la gateway; `0f1a680` negociación de la versión de MCP y motivo 8; `bba0192` YamlDotNet 18.1.2; `aa26455` documentación del código público; merges de las pull requests #82, #84, #85, #86, #87 y #88.

---

### 2026-12-25 y 26 · Historia 1.1, spec 2 de 3: el bff

**Qué se hizo:**
- **El alta y la lista de servidores en el bff** (`bmad-build` con TDD, ticket #83):
  - `POST /api/servers` valida el cuerpo y pide el alta a la gateway con la clave de servicio y un plazo de 30 s. Traduce sus 422 y 409 (motivos 1 a 8) y devuelve 201 con las herramientas activas, sin la credencial.
  - `GET /api/servers` lista los servidores con sus herramientas.
  - Los dos exigen el rol Admin y tienen su contrato en el OpenAPI generado.
  - `Domain.ProposedPolicy` se adelantó desde la historia 1.2.
- **El ciclo TDD:**
  - El autor de pruebas aislado escribió las pruebas, y el orquestador comprobó que fallaban antes de guardar sus hashes.
  - Una auditoría de la matriz de entradas y salidas encontró dos filas sin prueba, que el mismo autor cubrió.
  - La revisión con cuatro capas dio cinco correcciones, cada una con su prueba en rojo antes de arreglarla.
- **Norma de idioma nueva:** el código y toda salida del sistema van en inglés (logs, estados, ProblemDetails, excepciones, textos del OpenAPI y textos para el agente por MCP). Los comentarios y la documentación van en español, y la interfaz, en el idioma elegido. Se aplicó al bff y a la gateway, también a lo de historias anteriores. Los textos del OpenAPI salen de atributos en inglés. Después pasó a `CLAUDE.md` y a las normas fijas de `bmad-build` para todo el proyecto (pull request #89).
- **Un fallo de memoria que tumbó WSL:**
  - El implementador hizo que el controlador implementara un filtro de MVC. Sus métodos públicos pasaron a ser acciones, y ApiExplorer entró en una recursión que agotaba la memoria al generar el OpenAPI.
  - Se localizó ejecutando cada proyecto de pruebas con un límite de memoria (`systemd-run`), y el filtro pasó a su propio atributo.
- **Verificación final** proyecto a proyecto: 121 de 121 pruebas, todos los humos en verde y los hashes de las pruebas congeladas intactos.

**Herramienta y modelos:** Claude Code (CLI) desde VS Code, con `gh`, Docker Desktop, `dotnet` y `systemd-run`. Las skills fueron `bmad-build` y `/registro-ia`. La sesión principal usó Claude Opus 5.5 (366 respuestas). Hubo 6 subagentes:
  - Claude Opus 5.5 (53 respuestas): la revisión ciega, la de casos límite y la de huecos de verificación.
  - Claude Sonnet 5.5 y 5.6 (126 y 16 respuestas): el autor de pruebas, el implementador y la revisión de secretos.

**Prompts clave:**

1. «Continúa Holdpoint con la historia 1.1 «Registrar un servidor» (Issue #3), spec 2 de 3: el bff (ticket #83). […] Usa bmad-build con la ruta completa y TDD. […] Comprueba tú lo que digan los subagentes: el autor de pruebas ha llegado a dar por ejecutadas pruebas que no ejecutó.» → la spec 1.1.2 con sus criterios, el ciclo TDD y la verificación por el orquestador.
2. «Mantenla entera y adelanta ProposedPolicy a esta spec» → la spec sin partir y `ProposedPolicy` en el dominio.
3. «todos los mensajes de log, estados, descriptciones del API, todas las salidas del sistema van en ingles. En castellano van los cometnarios y la documentacion par ael desarrollador y el usuario. Los textes de interface en el idioma seleccionado» → la norma de idioma, aplicada al bff y a la gateway.
4. «sí, termina tú los arreglos proyecto a proyecto» → el orquestador terminó las correcciones ejecutando cada proyecto de pruebas por separado, con un límite de memoria, y así localizó el fallo de ApiExplorer.
5. «las normas de idiomas valen para todo el proyecto no solo la epica 1» → la norma en `CLAUDE.md` y en `bmad-build` (pull request #89).

**Criterio humano:**

- **Spec entera y `ProposedPolicy` adelantada:** era una sola capa, y partirla habría duplicado el ciclo TDD y la revisión sin ganar nada. `ProposedPolicy` es pequeño, y la 1.1 ya lo necesitaba para la política inicial de las herramientas.
- **Salidas del sistema en inglés, en todo el proyecto:** es el estándar del sector. Las salidas se consumen en herramientas y logs y las leen los agentes, y la documentación, que es para personas, va en español.
- **Una prueba congelada corregida con su visto bueno:** una prueba de la revisión daba por hecho que el YAML devolvía un booleano, y YamlDotNet devuelve el texto `"true"`. Lo corrigió el autor de pruebas y se rehízo su hash.
- **Vigilar a los subagentes:** siguiendo su norma, el orquestador volvió a ejecutar en persona cada suite que daban por ejecutada.

**Commits:** `2e4d2dc` alta y lista de servidores en el bff; `199beaa` contexto de la épica 1 con `ProposedPolicy` y el idioma; `056bb20` norma de idioma para todo el proyecto; `0165396` merge de la pull request #89.

### 2026-12-26 a 12-31 · Épica 1: registrar un servidor

**Qué se hizo:**
- **Las tres historias de la épica, completas** (`bmad-build` con TDD, autor de pruebas aislado y revisión):
  - **1.1, registrar un servidor:** el panel (spec 1.1.3), con la lista, el alta y un aviso si se sale mientras conecta.
  - **1.2, ver las herramientas:** la ficha con la clasificación y la política efectiva de cada una, y la tabla `tool_settings` (migración V005).
  - **1.3, volver a leer las herramientas:** relectura atómica que conserva los ajustes, y lectura coherente del servidor en el bff (migración V006, solo permisos).
- **Cambios pedidos por Francisco al probar el producto**, cada uno con su Issue:
  - El alta en un diálogo sobre la lista (#94).
  - La credencial opcional (#96, migración V004).
  - El número de herramientas y la última lectura en la ficha (#97).
  - El resultado de la relectura en un diálogo (#98).
- **Fallos encontrados en pruebas y revisiones, y corregidos:**
  - El carácter nulo en el alta (#90) y la URL sin `http://` o `https://` (#91), en una prueba exploratoria.
  - Un servidor con herramientas no válidas daba un error de la pasarela (#92).
  - El plazo de 10 s no cubría el cierre de la sesión MCP, que podía tardar unos 100 s (#99), y el foco se perdía si fallaba la relectura (#100). Los encontró `/revision-adversarial` sobre la épica entera.
- **Pruebas a mano con servidores MCP reales** desde el panel, además del servidor de ejemplo.
- **Fuera de alcance:** OAuth y `Basic` hacia los servidores MCP pasaron a las líneas futuras del PRD.
- **Verificación al cerrar:** 226 pruebas de .NET y 166 del panel en verde en local. La CI se comprueba en la pull request.

**Herramienta y modelos:** Claude Code desde VS Code, con `gh`, Docker Desktop, `dotnet` y Chromium sin interfaz. Las skills fueron `bmad-build`, `/revision-adversarial` y `/registro-ia`. Las sesiones usaron Claude Opus 5.6 (unas 1.000 respuestas). En los subagentes, Claude Opus 5.6 (unas 370), Claude Sonnet 5.6 (unas 460) y Claude Haiku 5.5 (17).

**Prompts clave:**

1. «1. A 2. A 3 mantenla entera. Salir mientras conecta: ¿podemos añadir un dialogo que advierta de que se interrumpirá el intento de conexion? […]» → la spec 1.1.3 aprobada entera, con el diálogo «¿Salir del alta?».
2. «se puede hacer una prueba sobre los qhemos implementado? una prueba exploratoria» → la prueba exploratoria de la que salieron #90 y #91.
3. «si existen servidores mcp sin credencial, el campo no deberia ser obligatorio» → la credencial opcional en todas las capas y en el PRD (#96).
4. «/bmad-build Historia 1.3 «Volver a leer las herramientas» […] La relectura es atómica: si falla (409 o 422), no cambia nada, tampoco tools_read_at. Ten en cuenta también dos relecturas simultáneas del mismo servidor. […] Para y enséñame la spec antes de implementar.» → la historia 1.3, con la spec revisada antes del código.
5. «el resultado de actualizar la herramienta deberia salir en un cuadro de texto emergente» → el diálogo «Herramientas leídas» (#98).

**Criterio humano:**

- **El alta, en un diálogo sobre la lista:** para no perder el contexto. Es un formulario corto y la lista sigue a la vista.
- **Aviso al salir mientras conecta:** para no dejar dudas. Sin él, no quedaría claro si el servidor se ha registrado o no.
- **El resultado de la relectura, en un diálogo con «Cerrar»:** Claude recomendaba un aviso flotante, y Francisco lo descartó para que el resultado no pase inadvertido, porque han cambiado las herramientas del servidor.
- **Una credencial guardada que no se puede descifrar responde «El servidor no aceptó la credencial»:** orienta mejor, porque señala la credencial en vez de culpar a la pasarela.
- **Credencial opcional:** si hay servidores MCP sin credencial, el campo no puede ser obligatorio.
- **Pruebas congeladas:** en el diálogo del alta y en la credencial opcional, Francisco pidió ver la lista de las que cambiaban antes de autorizarlo.

**Commits:** `7cb47e2` lista y alta en el panel; `eebe32a` y `22ce25a` arreglos de #90 y #91; `f135c7f` herramientas no válidas (#92); `7ef4967` alta en un diálogo (#94); `6e6d285` credencial opcional (#96); `059832f`, `28f4020` y `83fdbc9` historia 1.2; `9efa0f3`, `0a7e651`, `0b4153e` y `6c9e561` historia 1.3; `9df2741` datos en la ficha (#97); `a208adc` diálogo del resultado (#98); `bbabb4e` y `2eae90e` arreglos de la revisión de la épica (#99 y #100).

### 2026-12-31 a 2027-01-02 · Épica 2: políticas de las herramientas

**Qué se hizo:**
- **Replanificación:** la épica 2 se adelanta a la 3 y se hace completa, con la historia 2.2, recortada el 25 de diciembre (`bmad-correct-course` en versión ligera, pull request #103). Antes se fusionaron las de la épica 1 (#101 y #102).
- **Las dos historias de la épica** (`bmad-build` con TDD, autor de pruebas aislado y revisión de cuatro capas):
  - **2.1, cambiar la política:** `PUT /api/tools/{id}/policy` y un selector por herramienta que guarda al cambiarlo.
  - **2.2, corregir la clasificación:** `PUT /api/tools/{id}/classification` y su selector. La política propuesta se recalcula sola, y la manual no cambia. Los cambios de una misma herramienta salen en orden, de uno en uno.
- **Ampliación de la 2.2, pedida por Francisco con la historia ya integrada:** si una acción suya recalcula la política, sale «Recalculada: {política}» bajo su selector y se anuncia al lector de pantalla. El error de la política solo se ve mientras siga activa la que había al fallar, y un guardado que da error pero sí se hizo acaba en «✔ Guardado».
- **Fallos encontrados en las revisiones, y corregidos con su prueba en rojo antes:**
  - El aviso no salía si el servidor se volvía a pedir antes de llegar la respuesta. Lo señaló el propio implementador.
  - La revisión de la ampliación encontró cuatro más, entre ellos los anuncios callados al saltar de un servidor a otro, y seis comportamientos que ninguna prueba vigilaba.
  - `/revision-adversarial` sobre la épica entera dio dos fallos menores: se corrigió el aviso que borraba una relectura en marcha, y el otro se dejó.
- **Pruebas que nacen en verde:** se comprobaron introduciendo errores a propósito en una copia fuera del repo, para ver que los detectan.
- **Verificación al cerrar:** 229 pruebas del panel en verde en local, y 248 de .NET al terminar el backend de la 2.2, que no cambió después. En Chromium, con el bff simulado, el foco, los avisos y el ancho de las columnas. No se probó con un lector de pantalla real. La CI de la pull request #104 pasó entera.

**Herramienta y modelos:** Claude Code desde VS Code, con `gh`, Docker Desktop, `dotnet` y Chromium sin interfaz. Las skills fueron `bmad-build`, `/revision-adversarial` y `/registro-ia`. Las tres sesiones usaron Claude Opus 5.6 (unas 470 respuestas). En los subagentes, Claude Opus 5.6 (unas 250, sobre todo de revisión) y Claude Sonnet 5.6 (unas 210, sobre todo el autor de pruebas y el implementador).

**Prompts clave:**

1. «vamos a hacer la epica 2 completa. seguimos el plan inicial. vamos bien de tiempo» → la historia 2.2 recuperada y la épica 2 antes que la 3, en el PRD, las épicas y `CLAUDE.md` (#103).
2. «/bmad-build Historia 2.1 «Cambiar la política de una herramienta» […] En el panel, decide en la spec qué pasa si se cambian dos selectores seguidos, si se cambia dos veces el mismo antes de que responda, y si se pulsa «Volver a leer herramientas» con un cambio en curso. Una respuesta antigua no puede pisar un dato más nuevo. […]» → la cola de envíos por herramienta, que la 2.2 reutilizó.
3. «Lector de pantalla: cualquier cambio tiene que ser advertido al usuario. Error de la política: si el error no es de la politica activa, no se puede marcar. El usuario debe saber si la politica se recalcula y a cual.» → la ampliación de la 2.2, con cinco criterios nuevos (AC-9 a AC-13).
4. «`edit_task` es codigo, o tecnico, el usuario no lo entenderia. pon un nombre entendible […]» → el aviso, sin el nombre técnico: «Política recalculada: permitir».
5. «sí, arregla el aviso que se pierde y deja el otro» → el último arreglo de la épica antes de la pull request #104.

**Criterio humano:**

- **La épica 2, completa:** Claude recomendaba hacer solo la 2.1. Francisco recuperó la 2.2 porque iba bien de tiempo y porque, sin ella, la épica quedaba coja: se cambiaba la política sin poder corregir la clasificación.
- **Marca «Manual» en la clasificación corregida:** Claude proponía no poner ninguna, como en la maqueta. Francisco la pidió para distinguir de un vistazo lo que corrigió una persona de lo que dedujo Holdpoint.
- **Avisar de la política recalculada, pero solo por acciones propias:** lo que importa es que quien actúa sepa qué ha provocado. Los cambios de otros administradores no se avisan.
- **Sin nombres técnicos en los avisos:** el usuario no los entendería.
- **Un fallo menor que se deja:** el error de la política que desaparece tras dos fallos seguidos es muy improbable, y el valor que se ve es el real.
- **Pruebas congeladas:** en las dos historias, Francisco vio la lista de las que cambiaban antes de autorizarlo.

**Commits:** `fba6667` épica 2 completa y antes que la 3; `7aab9ff` y `d2df540` historia 2.1; `0a29800` y `dca27b3` historia 2.2; `de7d171` aviso de política recalculada; `4b62d75` arreglo de la revisión de la épica; `e080f23` integración en `epic/33-politicas`.

---

## 1. Descripción general del producto

**Prompt 1:** (sesión 3, brief con BMAD) «1. En mi opinion la diferencia la marca la ligereza del proyecto. Conbinado con que es libre y de código abierto. […] Delego en ti que los revises y compares con nuestra oferta. […]» → sección «Qué lo diferencia» del brief, con siete alternativas comparadas.

**Prompt 2:** (sesión 3) «tengo una duda, lo de la "distribución de arnes" ahora que lo veo no me gusta tanto. parece un añadido poco integrado. tengo la sensación de que nos desvia del objetivo real» → la visión del brief se queda en controlar lo que hacen los agentes.

**Prompt 3:** (sesión 3, PRD con BMAD) «c) Uno de los sentido del MVP es que sea el propio cliente quien te ayude a orientar la evolución del producto. Si ya lo tienes todo decidido, ocupaste el backlog por mucho tiempo restirngiendo lo que el cliente demanda.» → MVP acotado a las cinco historias imprescindibles, con el resto en «Líneas futuras» del PRD.

---

## 2. Arquitectura del Sistema

### **2.1. Diagrama de arquitectura:**

**Prompt 1:** (sesión 5, arquitectura con BMAD) «B. quiero módulos distibuidos, searación clara de responsabilidades. Si se necesita alta disponibilidad, que en un servicio de estas características me parece oportuno, no quiero rehacer todo el sistema.» → topología de servicios distribuidos y su diagrama de dependencias (AD-1, AD-2).

**Prompt 2:** (sesión 5) «5: El modo con estado es mas seguro, estable y sencillo. Pero el stateless favorece la alta disponibilidad, acualizaciones de la plataforma sin interrupciones. Necesito mas argumentos para convencerme.» → transporte MCP sin estado, con la sesión emitida por la gateway, y servicios sin estado de negocio en memoria (AD-1, AD-6).

**Prompt 3:** (sesión 5) «3 : Creo que encaja mejor en una infraestructura distirbuida. […] El revisor es una pieza intercambiable. Ahora uso un LLM local, luego uno de subscripción, luego decido que no aporta y lo elimino.» → el supervisor como servicio propio en el diagrama, al que solo llama la gateway (AD-8).

### **2.2. Descripción de componentes principales:**

**Prompt 1:** (sesión 5) «Redis. El supervisor como servicio» → reparto de componentes: gateway, api (hoy, el bff, desde AD-21), supervisor, panel, Redis y PostgreSQL (AD-1, AD-8).

**Prompt 2:** (sesión 5) «con biblioteca. pregunta 7 un único servicio que escribe en cada tabla, la pasarela como dueña de servidores y credenciales, y la credencial cifrada.» → biblioteca de dominio compartida y propiedad de los datos (AD-3, AD-9, AD-10).

**Prompt 3:** (revisión de coherencia) «quiero Separación de capa de presentacion, transformers y controllers. bff» → la api pasa a ser el BFF del panel, con controllers, presentación, transformers, servicios y datos (AD-21).

### **2.3. Descripción de alto nivel del proyecto y estructura de ficheros**

**Prompt 1:** (sesión 1, Claude Code) «Lee docs/plan-arranque.md y ejecuta la sesión 1. Antes de tocar nada, dame el plan paso a paso y dime qué necesitas de mí […]» → estructura del repositorio y arnés del proyecto.

**Prompt 2:** (revisión de coherencia) «quiero Separar todas las SQL del código. deben tener una parte propia […]» → carpeta `db/` con migraciones y consultas, sin EF Core (AD-22).

**Prompt 3:** (revisión de coherencia) «IU por componentes reutilizables» → panel en tres capas (`ui/`, `components/`, `pages/`) con catálogo en Storybook (AD-23).

### **2.4. Infraestructura y despliegue**

**Prompt 1:** (sesión 5) «la bbdd (postgresql) esta en un docker ¿como la hacemos persistente ante la parada del docker?» y «añade la advertencia y el pg_dump al documento» → volumen con nombre `pgdata`, advertencia sobre `down -v` y copia con `pg_dump`.

**Prompt 2:** (sesión 5) «2 : EL cambio a Redis, frent a LISTEN/NOTIFY de PostgreSQL, es coherente con la decisión de prepararse para la probable evolución del producto. […] deja la base bien que los cimientos sean escalables y cambia lo de enciam cuando y como lo necesites.» → Redis como timbre entre servicios y backplane de SignalR, con PostgreSQL como única fuente de verdad (AD-2).

**Prompt 3:** (sesión 5) «Nuevo: - .NET 10 - PostgreSQl 18 - Redis» → la pila del despliegue, con las versiones comprobadas en la web y fijadas en la tabla «Stack» de la arquitectura.

### **2.5. Seguridad**

**Prompt 1:** (revisión de coherencia) «como vamos a hacer la proteccion de secretos, la implementa bmad?» → protección en cuatro capas: arnés de Claude Code, gitleaks en el commit, gitleaks en CI y revisor de secretos en BMAD (AD-24).

**Prompt 2:** (revisión de coherencia) «9 : La fuga de secretos es un gravisimo error de seguridad. En desarrollo es habitual dejar claves olvidadas. […] Hay que bloquearlo, si no se vuelve un caos. Aqui la disciplina no es negociable.» → gitleaks obligatorio en el hook `pre-commit` (sin gitleaks no hay commit) y en CI sobre todo el historial (AD-24).

**Prompt 3:** (sesión 6) «¿porque necesitamos proteger la red interna?» y «si el admin registra un mcp local, tendra sus razones» → se analizó el riesgo de SSRF en el alta de servidores y se descartó: el administrador es de confianza y ya controla la instalación.

### **2.6. Tests**

**Prompt 1:** (revisión de coherencia) «bmad aplica tdd?» → se comprobó que BMAD declara TDD en la persona del desarrollador, pero su flujo no lo impone.

**Prompt 2:** (revisión de coherencia) «queiro que las pruebas las genere una subagente aislado del contexto. Quiero una prueba por cada criterio de aceptación […]» → TDD obligatorio en `bmad-build` con un autor de pruebas aislado y comprobación por hashes.

**Prompt 3:** (prueba de concepto) «lee poc/cierre-poc.md y ejecuta las tres pruebas pendientes, con una hora como máximo y el cierre» → comprobaciones de la pasarela contra un Claude Code real, que fijaron los supuestos que valida la historia 0.1.

---

## 3. Modelo de Datos

**Prompt 1:** (sesión 5) «11 : tabla de estado + registro de eventos. La s2 reglas tambien.» → tablas de estado más un registro de eventos de solo inserción, con el cambio y su evento en la misma transacción (AD-13, `docs/modelo-datos.md`).

**Prompt 2:** (revisión de coherencia) «las claves agenas se componen con el nombre literal de la tabla a la que se refieren. p.e. fk a la tabla `sessions` -> `sessions_id`» → convención de claves foráneas en todo el modelo.

**Prompt 3:** (revisión de coherencia) «los valores definidos para una columna, enumerdos, debenser numero con valor declarado de cada numero» → enumerados `smallint` con su tabla de valores.

---

## 4. Especificación de la API

**Prompt 1:** (sesión 5) «9 : la 3 propuestas.» → tres canales de autenticación: cookie para el panel, Bearer para los agentes y clave interna entre servicios (AD-14, `docs/api.md`).

**Prompt 2:** (revisión de coherencia) «tomamos el standar de http: `code` numerico, `code_desc` texto declarado. […]» → errores con `code`/`codeDesc` y `reason`/`reasonDesc`.

**Prompt 3:** (revisión de coherencia) «si, aplícalo. el código es la fuente de verdad. Haz el commit» → el código genera `docs/openapi.yaml`, con un hook que avisa y una prueba de contrato en CI (AD-20).

---

## 5. Historias de Usuario

**Prompt 1:** (sesión 3, PRD con BMAD) «los agentes ahora usaran un token y en el futuro se gestionaran desde el panel» → FR-10 del PRD: agentes con credencial fija en la configuración y su gestión desde el panel como línea futura.

**Prompt 2:** (sesión 6, épicas e historias con BMAD) «Criterios de aceptación comprobables, uno por cada consecuencia de su FR, porque cada uno será una prueba (TDD con subagente aislado). […]» → 25 historias con 194 criterios en Given/When/Then, cada una con su hito, FR, AD y capas (`epics.md`).

**Prompt 3:** (sesión 6, readiness) «sí, opción a) y los criterios de 2 a 5» → el objetivo del OpenAPI en `docs/openapi-objetivo.yaml` y los criterios que faltaban para dejar las historias listas para implementar.

---

## 6. Tickets de Trabajo

**Prompt 1:** (revisión de coherencia) «tenemos que seguir el readme» → épica como Issue padre, historia como sub-issue y un ticket por capa (backend, frontend, bd).

**Prompt 2:** (sesión 6) «Crea primero una épica completa (épica, historias y tickets), enséñamela con sus enlaces y, si la doy por buena, crea el resto.» → épica 1 creada por la API GraphQL con tipo, hito, padre y «Capa», y revisada antes de seguir.

**Prompt 3:** (sesión 6) «sí, adelante con el resto» → dos subagentes con Sonnet redactan los tickets de las demás épicas, y un script crea los 77 Issues, comprobados después por la API.

---

## 7. Pull Requests

**Prompt 1:** (inicio de la épica 0) «Vamos a establecer el procedimiento de trabajo para las ramas del repositorio. […] Las Epicas se integran con Pull Requests. Todo lo que entra en main entra por Pull Requests. Protege la rama `main` con estas 2 normas.» → flujo `epic/` y `task/` en el hook, `main` protegida en GitHub y primera pull request interna, la [#80](https://github.com/FranciscoDeLaPuente/holdpoint/pull/80). Hasta la entrega 1 no hubo pull requests: la integración fue con `git merge --no-ff` en local.

**Prompt 2:** (épica 0) «Lleva los tres hallazgos menores a deferred-work.md y abre la PR» → pull request [#81](https://github.com/FranciscoDeLaPuente/holdpoint/pull/81) de `epic/14-base` contra `main`, con las siete historias, la revisión adversarial y cómo se probó.

**Prompt 3:** (épica 0) «si, separalo. pero los test de humo, no van el en push de la epica, van en la PR. […] Se deb corregir antes de integrar» y «sí, muévelo a humo.yml y márcalo como requerido» → `humo.yml` solo en las pull requests hacia `main` y «Humo (Linux)» requerido en su protección.
