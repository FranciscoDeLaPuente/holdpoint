# Holdpoint

Holdpoint es una torre de control para agentes de IA: una pasarela MCP que aplica a cada llamada una política (permitir, bloquear o pedir aprobación), comprueba con un supervisor si encaja con la tarea declarada y lo registra todo para poder reproducir la sesión. Es el proyecto final (TFM) del curso AI4Devs de LIDR, de Francisco de la Puente.

- Producto: el [PRD](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md) manda. La [visión](docs/vision/vision-producto.md) es la entrada histórica de la que salió.
- Plan de sesiones y decisiones: [docs/plan-arranque.md](docs/plan-arranque.md).

## Alcance y calendario

La entrega 1 (solo documentación) se cerró el 3 de diciembre con la rama `feature/entrega-1-fpg`, y la prueba de concepto ya está en `main`. Ahora toca implementar: la entrega 2 es el corte del PRD (§7.1) y la entrega final, el resto de las épicas. BMAD tiende a ampliar el alcance buscando calidad, y eso acaba en una bola de nieve. Estas reglas valen para todas las sesiones:

| Hito | Contenido | Rama | Fecha |
| --- | --- | --- | --- |
| Entrega 1 | Documentación (README y `Prompts.md`) | `feature/entrega-1-fpg` | Entregada el 3 dic |
| Entrega 2 | Historias 0.1 a 0.6 y épica 1, de extremo a extremo | `feature/entrega-2-fpg` | Por fijar |
| Entrega final | Épicas 2 a 5 y 0.7, con pruebas unitarias, de integración y E2E | `final-project-fpg` | Por fijar |

1. **El alcance es el de la visión, concretado en el PRD, que manda:** las cinco historias imprescindibles del MVP. Nada nuevo entra, ni se diseña ni se implementa, sin el visto bueno explícito de Francisco. Los cambios al plan aprobados van con `bmad-correct-course`, en su versión más ligera.
2. **Lo que BMAD proponga fuera de alcance va a una lista de líneas futuras** en el PRD, no a la UX, la arquitectura, las épicas ni el código.
3. **Lo justo:** cada historia implementa sus criterios de aceptación y nada más. Mejor corto y coherente que completo.
4. **Las fechas mandan.** Si una sesión se alarga, se recorta profundidad o alcance, nunca la fecha de entrega.
5. **Sin extras por defecto:** en BMAD se elige el camino más ligero, y se dice que no a la elicitación avanzada, al party mode y a los pasos opcionales, salvo que Francisco los pida.

**Épicas:** una por cada historia imprescindible, más una épica 0 con la base: la validación de los supuestos de AD-5 y AD-6 como primera historia, el esqueleto conectado (compose, migraciones, `Holdpoint.Domain` y CI; Redis entra con la épica 3), el acceso y los roles (FR-1, FR-2), el servidor de ejemplo y el `managed-settings.json` de ejemplo. La épica 0 no añade funcionalidad de negocio. El reparto completo de los FR y de los NFR, la secuencia y el corte de la entrega 2 están en el PRD (§7.1).

**Pruebas:** TDD obligatorio en todas las historias con código, con las pruebas escritas por un subagente aislado (arquitectura, convención «Pruebas», y `_bmad/custom/`). Las validaciones con un agente real (la primera historia de la épica 0) y las mediciones de SM-3 y SM-C1 son comprobaciones manuales con su informe, fuera del ciclo TDD.

**Si hay riesgo, se recorta en este orden** (el paso 1 ya se aplicó: las deseables están en líneas futuras; el 2 ya no procede, porque la UX tiene maquetas):

1. Las deseables (freno automático por bucle y hook de Claude Code) quedan fuera del todo.
2. La UX se queda en un listado de pantallas con su contenido, sin maquetas.
3. La práctica de ingeniería que no pide el PRD se simplifica antes que cualquier historia: Storybook sin una historia por estado (AD-23), la prueba de contrato del OpenAPI (AD-20) y la búsqueda de SQL en CI (AD-22).
4. La historia 5 se simplifica: la lista de sesiones y la lista plana de los eventos de cada una, sin la línea de tiempo.
5. La historia 2 se simplifica: políticas manuales, sin propuesta inicial según el riesgo de cada herramienta.
6. La aprobación en tiempo real (historia 3) y el supervisor (historia 4) no se recortan: son el núcleo y lo que diferencia el producto.

## Dónde vive cada cosa

| Ruta | Contenido |
| --- | --- |
| `README.md` | Ficha de la entrega (plantilla de LIDR). Se compone a partir de los artefactos de BMAD: los resume y enlaza, no los copia |
| `Prompts.md` | Registro del uso de la IA. Lo mantiene `/registro-ia` |
| `_bmad/` | Instalación de BMAD 6.12. No se edita a mano; la configuración propia va en `_bmad/custom/` |
| `_bmad-output/` | Artefactos de BMAD (brief, PRD, UX, arquitectura, épicas), en su estructura estándar |
| `docs/` | Solo lo que BMAD no genera: visión, plan, `entrada-bmad.md` y lo que falte de modelo de datos o API |
| `.claude/` | `settings.json`, hooks, skills (las propias y las de BMAD) y herramientas para documentar en `scripts/` (`capturas-ux.py` regenera las capturas del README desde las maquetas; `crear-issues.py` crea en GitHub las épicas, historias y tickets de una especificación JSON, con `issues-state.json` para no duplicarlos) |
| `.githooks/` | Convenciones de ramas y commits (`convenciones.py`) y hook `commit-msg` de git |
| `.registro-ia/` | Prompts en bruto. En `.gitignore`: nunca se sube |
| `poc/` | Prueba de concepto de la pasarela, terminada y fusionada tras la entrega 1. Es referencia: no se amplía ni se reutiliza su código |

`src/`, `tests/`, `db/`, `deploy/` y `.github/` se crean con la épica 0, siguiendo el reparto de la arquitectura de BMAD (Structural Seed). No se inventan carpetas fuera de ese reparto.

## Reglas

- **Una rama por historia**, `feature/<n.º de Issue>-<slug>` (por ejemplo, `feature/17-solucion-y-ci`), con los commits de sus tickets y `Refs #n` en cada uno.
- **Pull requests:** la entrega es una rama más el Typeform, nunca una pull request, y nunca se abre una contra el repo de LIDR. **Cada historia se integra en `main` con una pull request interna** (de su rama a `main` de este repo), revisada antes de fusionar (`/revision-adversarial` o `bmad-code-review`) y fusionada con commit de merge; son las que documenta la sección 7 de la plantilla. La documentación y el arnés pueden seguir integrándose en local con `git merge --no-ff`.
- **Las ramas de entrega** (`feature/entrega-2-fpg` y `final-project-fpg`) se crean desde `main` el día del envío, cuando todas las historias de ese hito están en `done`.
- **Nada de secretos** en el repo: solo `.env.example` con valores de prueba.
- **Todo en español**: documentos, commits, Issues y comentarios en el código.
- **Implementación con BMAD:** cada historia pasa por `bmad-build`, que crea su fichero en `_bmad-output/implementation-artifacts/` y mantiene `sprint-status.yaml`. Al cambiar el estado de una historia, se refleja en su Issue y en el tablero.
- **Modelos**: Opus para razonar (brief, PRD, UX, arquitectura, revisión de código); Sonnet para generar código y tareas mecánicas. En las skills y subagentes propios se fija con `model:` en la cabecera. Las skills de BMAD (`bmad-*`) no se editan, así que su modelo se elige al abrir la sesión (`/model`).
- **Seguimiento en GitHub**: un Issue por trabajo, con su tipo de issue (`Feature`, `Task`, `Ticket` o `Bug`) y los hitos «Entrega 1», «Entrega 2» y «Entrega final». Los tickets llevan además el campo de issue «Capa» (Backend, Frontend o BD). El tipo `Ticket` y el campo «Capa» son de la cuenta, no solo del repo. La prueba de concepto es el Issue #1, con la etiqueta `poc`, y todos los commits de `poc/pasarela` llevan `Refs #1`. El Project de GitHub «Holdpoint» (público, https://github.com/users/FranciscoDeLaPuente/projects/2) refleja los Issues; BMAD manda sobre el estado de las historias y el tablero solo lo refleja, con esta equivalencia en su columna `Status`: `backlog` y `ready-for-dev` → Todo; `in-progress` y `review` → In Progress; `done` → Done.
- **De BMAD a Issues** (siguiendo la plantilla del README, que separa historias y tickets): cada épica es un Issue padre de tipo `Feature`; cada historia, un sub-issue de su épica de tipo `Task`; y cada historia tiene un ticket por capa que toca, como sub-issue de tipo `Ticket`, con el campo «Capa» y el detalle para hacerlo de principio a fin. Las historias de infraestructura (compose, CI, validaciones, ficheros de ejemplo) llevan sus tickets con la capa Backend. Los fallos son de tipo `Bug`. Lo que está en el corte de la entrega 2 (PRD, §7.1) va al hito «Entrega 2»; el resto, a «Entrega final». Cada historia y cada ticket llevan su hito; el Issue de una épica repartida entre entregas lleva el de su última historia. La comprobación de que todo está listo para implementar se hace antes de crear los Issues.

## Ramas

Formato: `main`, `feature/entrega-N-fpg` y `final-project-fpg` (las de LIDR; la final, sin `feature/`) o `<tipo>/<slug-en-kebab-case>`, con el número de Issue opcional al principio del slug: `feature/12-registrar-servidor`, `fix/34-timeout-espera`, `docs/arquitectura`. Los tipos permitidos están en `.githooks/convenciones.py`.

**No se commitea directamente en `main`.** Cada cambio va en una rama (`docs/...`, `chore/...`) y se integra en `main` con `git merge --no-ff <rama>` en local, o, desde la entrega 2 y para las historias, con una pull request interna fusionada con commit de merge (ver «Reglas»). Los merges sí se permiten en `main`; los commits, no.

## Commits

Conventional Commits: `<tipo>(<ámbito opcional>): <descripción>`.

- Descripción en presente (`añade`, `corrige`), en minúscula y sin punto final. Los tipos y el límite del asunto (72 caracteres) están en `.githooks/convenciones.py`.
- `Refs #n` en el cuerpo cuando haya Issue.

**Cómo se hacen cumplir.** Las reglas están en un solo sitio, `.githooks/convenciones.py`; este fichero no las copia, para que no se desincronicen:

- Hook `PreToolUse` de Claude Code: bloquea los `git checkout -b`, `git switch -c`, `git branch` y `git commit -m` que no cumplan, cualquier `git commit` estando en `main`, los que se saltan los hooks de git (`--no-verify`, `-n` o `-c core.hooksPath`) y los comandos que nombran `.env` (salvo `.env.example`), `*.pem`, `*.key` o las variables de emergencia.
- Hook `commit-msg` de git: valida todos los commits, también los manuales.
- Hook `pre-commit` de git: rechaza los commits directos en `main`, también los manuales. Solo una persona, en su terminal, puede saltárselo con `HOLDPOINT_PERMITIR_MAIN=1`; el hook de Claude Code bloquea cualquier comando que mencione esa variable.
- Hook `pre-commit` de git, también: pasa gitleaks por lo que se va a commitear y rechaza los secretos (AD-24). Necesita gitleaks instalado; sin él no hay commit. La salida de emergencia es `HOLDPOINT_OMITIR_GITLEAKS=1`, con la misma regla que la de `main`.

Los hooks de git (`commit-msg` y `pre-commit`) se activan una vez tras clonar con `git config core.hooksPath .githooks`.

## Registro de IA

- Cada prompt se captura solo (hook `UserPromptSubmit` → `.claude/hooks/registrar-prompt.sh` → `.registro-ia/AAAA-MM-DD.jsonl`).
- **Ejecuta `/registro-ia` al cerrar cada hito**: sesión 1, prueba de concepto, brief y PRD, UX, arquitectura, tickets y entrega 1 (ya hechos); en adelante, cada épica, la entrega 2 y la entrega final. Si un hito se cierra sin haberla ejecutado, recuérdaselo a Francisco.
- `cleanupPeriodDays: 180` para conservar las transcripciones hasta la entrega final.

## Skills

- Propias: `/registro-ia [hito]` actualiza `Prompts.md`; `/revision-adversarial [rama base]` hace una revisión hostil del diff de la rama, en contexto aislado con Opus, y solo informa.
- Las de BMAD empiezan por `bmad-`. El punto de entrada es `/bmad-help`.
- BMAD se queda en la 6.12.4, la última estable. No se actualiza a la 7 (alfa, retira `bmad-create-epics-and-stories`) hasta que sea estable y pase la entrega final. Sus fallos conocidos se parchean desde `_bmad/custom/`, nunca editando `_bmad/` ni las skills. Hoy hay uno: `bmad-create-epics-and-stories` no encuentra el PRD ni la arquitectura en sus carpetas por ejecución (issues #2885 y #3189), y `_bmad/custom/bmad-create-epics-and-stories.toml` se los da.
