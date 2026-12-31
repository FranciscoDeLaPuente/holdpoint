# Holdpoint

Holdpoint es una torre de control para agentes de IA: una pasarela MCP que aplica a cada llamada una política (permitir, bloquear o pedir aprobación), comprueba con un supervisor si encaja con la tarea declarada y lo registra todo para poder reproducir la sesión. Es el proyecto final (TFM) del curso AI4Devs de LIDR, de Francisco de la Puente.

- Producto: el [PRD](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md) manda. La [visión](docs/vision/vision-producto.md) es la entrada histórica de la que salió.
- Plan de sesiones y decisiones: [docs/plan-arranque.md](docs/plan-arranque.md).

## Alcance y calendario

La entrega 1 (solo documentación) se cerró el 3 de diciembre con la rama `feature/entrega-1-fpg`, y la prueba de concepto ya está en `main`. Ahora toca implementar: la entrega 2 es el corte del PRD (§7.1) y la entrega final, el resto de las épicas. BMAD tiende a ampliar el alcance buscando calidad, y eso acaba en una bola de nieve. Estas reglas valen para todas las sesiones:

| Hito | Contenido | Rama | Fecha |
| --- | --- | --- | --- |
| Entrega 1 | Documentación (README y `Prompts.md`) | `feature/entrega-1-fpg` | Entregada el 3 dic |
| Entrega 2 | Épica 0 y épica 1, de extremo a extremo | `feature/entrega-2-fpg` | 22 ene 2027 («código funcional»; fecha de referencia de LIDR, no obligatoria) |
| Entrega final | Épicas 2, 3, 4 y 5, en ese orden, con pruebas unitarias, de integración y E2E | `final-project-fpg` | 11 feb 2027, al final del día. Del 5 al 11 de febrero, sin código nuevo: solo documentación, vídeo y revisión |

1. **El alcance es el de la visión, concretado en el PRD, que manda:** las cinco historias imprescindibles del MVP. Nada nuevo entra, ni se diseña ni se implementa, sin el visto bueno explícito de Francisco. Los cambios al plan aprobados van con `bmad-correct-course`, en su versión más ligera.
2. **Lo que BMAD proponga fuera de alcance va a una lista de líneas futuras** en el PRD, no a la UX, la arquitectura, las épicas ni el código.
3. **Lo justo:** cada historia implementa sus criterios de aceptación y nada más. Mejor corto y coherente que completo.
4. **Las fechas mandan.** Si una sesión se alarga, se recorta profundidad o alcance, nunca la fecha de entrega.
5. **Sin extras por defecto:** en BMAD se elige el camino más ligero, y se dice que no a la elicitación avanzada, al party mode y a los pasos opcionales, salvo que Francisco los pida.

**Épicas:** una por cada historia imprescindible, más una épica 0 con la base: la validación de los supuestos de AD-5 y AD-6 como primera historia, el esqueleto conectado (compose, migraciones, `Holdpoint.Domain` y CI; Redis entra con la épica 3), el acceso y los roles (FR-1, FR-2), el servidor de ejemplo y el `managed-settings.json` de ejemplo. La épica 0 no añade funcionalidad de negocio. El reparto completo de los FR y de los NFR, la secuencia y el corte de la entrega 2 están en el PRD (§7.1).

**Pruebas:** TDD obligatorio en todas las historias con código, con las pruebas escritas por un subagente aislado (arquitectura, convención «Pruebas», y `_bmad/custom/`). Las validaciones con un agente real (la primera historia de la épica 0) y las mediciones de SM-3 y SM-C1 son comprobaciones manuales con su informe, fuera del ciclo TDD.

**Si hay riesgo, se recorta en este orden** (el paso 1 ya se aplicó: las deseables están en líneas futuras; el 2 ya no procede, porque la UX tiene maquetas; los pasos 3 a 5 se aplicaron el 25 de diciembre, con las fechas finales, y el 5 se deshizo el 31, así que la épica 2 se hace completa; las historias 1.3, 3.6 y 3.7 van al final de la cola de su épica, recortables si no da tiempo; calendario en `_bmad-output/planning-artifacts/sprint-change-proposal-2026-12-25.md`). Del 3 en adelante es el mismo orden que el PRD (§7.4) y el README:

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
| `.githooks/` | Convenciones de ramas y commits (`convenciones.py`) y hooks de git `commit-msg`, `pre-commit` y `pre-merge-commit` |
| `.registro-ia/` | Prompts en bruto. En `.gitignore`: nunca se sube |
| `poc/` | Prueba de concepto de la pasarela, terminada y fusionada tras la entrega 1. Es referencia: no se amplía ni se reutiliza su código |

`src/`, `tests/`, `db/`, `deploy/` y `.github/` se crean con la épica 0, siguiendo el reparto de la arquitectura de BMAD (Structural Seed). No se inventan carpetas fuera de ese reparto.

## Reglas

- **Ramas por work item** (ver «Ramas»): una por épica y una por historia (tarea), dentro de la de su épica. Los tickets no tienen rama.
- **Pull requests:** la entrega es una rama más el Typeform, nunca una pull request, y nunca se abre una contra el repo de LIDR. **Todo lo que entra en `main` entra por una pull request interna** de este repo, fusionada con commit de merge: cada épica, y cualquier cambio de documentación o del arnés. Antes de fusionar la de una épica se revisa (`/revision-adversarial` o `bmad-code-review`); son las que documenta la sección 7 de la plantilla. `main` está protegida en GitHub: no admite push directo.
- **Las ramas de entrega** (`feature/entrega-2-fpg` y `final-project-fpg`) se crean desde `main` el día del envío, cuando todas las historias de ese hito están en `done`.
- **Nada de secretos** en el repo: solo `.env.example` con valores de prueba.
- **Idioma.** En español: documentos, commits, Issues, comentarios del código y la documentación para quien desarrolla y para quien usa el producto. En inglés: el código y toda salida del sistema (mensajes de log, estados, títulos y `detail` de `ProblemDetails`, mensajes de excepción, textos del OpenAPI y textos que recibe el agente por MCP). Los textos del OpenAPI salen de atributos en inglés, no de los comentarios XML. Los textos de la interfaz, en el idioma seleccionado (`t()` del panel).
- **Implementación con BMAD:** cada historia pasa por `bmad-build`, que crea su fichero en `_bmad-output/implementation-artifacts/` y mantiene `sprint-status.yaml`. Al cambiar el estado de una historia, se refleja en su Issue y en el tablero.
- **Modelos**: Opus para razonar (brief, PRD, UX, arquitectura, revisión de código); Sonnet para generar código y tareas mecánicas. En las skills y subagentes propios se fija con `model:` en la cabecera. Las skills de BMAD (`bmad-*`) no se editan, así que su modelo se elige al abrir la sesión (`/model`).
- **Seguimiento en GitHub**: un Issue por trabajo, con su tipo de issue (`Feature`, `Task`, `Ticket` o `Bug`) y los hitos «Entrega 1», «Entrega 2» y «Entrega final». Todos los Issues se asignan a Francisco al crearlos (`--assignee FranciscoDeLaPuente`). Los tickets llevan además el campo de issue «Capa» (Backend, Frontend o BD). El tipo `Ticket` y el campo «Capa» son de la cuenta, no solo del repo. La prueba de concepto es el Issue #1, con la etiqueta `poc`, y todos los commits de `poc/pasarela` llevan `Refs #1`. El Project de GitHub «Holdpoint» (público, https://github.com/users/FranciscoDeLaPuente/projects/2) refleja los Issues; BMAD manda sobre el estado de las historias y el tablero solo lo refleja, con esta equivalencia en su columna `Status`: `backlog` y `ready-for-dev` → Todo; `in-progress` y `review` → In Progress; `done` → Done.
- **De BMAD a Issues** (siguiendo la plantilla del README, que separa historias y tickets): cada épica es un Issue padre de tipo `Feature`; cada historia, un sub-issue de su épica de tipo `Task`; y cada historia tiene un ticket por capa que toca, como sub-issue de tipo `Ticket`, con el campo «Capa» y el detalle para hacerlo de principio a fin. Las historias de infraestructura (compose, CI, validaciones, ficheros de ejemplo) llevan sus tickets con la capa Backend. Los fallos son de tipo `Bug`. Lo que está en el corte de la entrega 2 (PRD, §7.1) va al hito «Entrega 2»; el resto, a «Entrega final». Cada historia y cada ticket llevan su hito; el Issue de una épica repartida entre entregas lleva el de su última historia. La comprobación de que todo está listo para implementar se hace antes de crear los Issues.

## Ramas

Las ramas se crean según el work item con el que se trabaja:

| Work item | Tipo de Issue | Rama | Parte de | Se integra en |
| --- | --- | --- | --- | --- |
| Épica | `Feature` | `epic/<n.º de Issue>-<slug>` | `main` | `main`, por pull request |
| Historia (tarea) | `Task` | `task/<n.º de Issue>-<slug>` | la rama `epic/` de su épica | la rama de su épica, con `git merge --no-ff` en local |
| Ticket | `Ticket` | Sin rama: se hace en la de su tarea, con `Refs #n` del ticket en sus commits | | |

Ejemplo: `epic/14-base` y, dentro, `task/15-validar-supuestos-ad-5-y-ad-6`. Cada rama se integra en la misma de la que partió.

Lo que no es de un work item (documentación, arnés, fallos) va en `<tipo>/<slug-en-kebab-case>` desde `main` y vuelve por pull request: `docs/arquitectura`, `chore/hooks`, `fix/34-timeout-espera`. Las de LIDR son `feature/entrega-N-fpg` y `final-project-fpg` (la final, sin `feature/`). Los tipos permitidos están en `.githooks/convenciones.py`.

**En `main` no se commitea ni se fusiona en local.** Solo se actualiza desde `origin` (`git pull --ff-only`).

## Commits

Conventional Commits: `<tipo>(<ámbito opcional>): <descripción>`.

- Descripción en presente (`añade`, `corrige`), en minúscula y sin punto final. Los tipos y el límite del asunto (72 caracteres) están en `.githooks/convenciones.py`.
- `Refs #n` en el cuerpo cuando haya Issue.

**Cómo se hacen cumplir.** Las reglas están en un solo sitio, `.githooks/convenciones.py`; este fichero no las copia, para que no se desincronicen:

- Hook `PreToolUse` de Claude Code: bloquea los `git checkout -b`, `git switch -c`, `git branch` y `git commit -m` que no cumplan, las ramas `epic/` que no parten de `main` y las `task/` que no parten de una `epic/`, cualquier `git commit` o `git merge` estando en `main` (salvo `--ff-only`), los que se saltan los hooks de git (`--no-verify`, `-n` o `-c core.hooksPath`) y los comandos que nombran `.env` (salvo `.env.example`), `*.pem`, `*.key` o las variables de emergencia.
- Hook `commit-msg` de git: valida todos los commits, también los manuales.
- Hooks `pre-commit` y `pre-merge-commit` de git: rechazan los commits y los merges en `main`, también los manuales. Solo una persona, en su terminal, puede saltárselos con `HOLDPOINT_PERMITIR_MAIN=1`; el hook de Claude Code bloquea cualquier comando que mencione esa variable.
- Hook `pre-commit` de git, también: pasa gitleaks por lo que se va a commitear y rechaza los secretos (AD-24). Necesita gitleaks instalado; sin él no hay commit. La salida de emergencia es `HOLDPOINT_OMITIR_GITLEAKS=1`, con la misma regla que la de `main`.
- GitHub: `main` protegida, con pull request obligatoria también para la persona administradora y sin push forzado ni borrado.

Los hooks de git (`commit-msg`, `pre-commit` y `pre-merge-commit`) se activan una vez tras clonar con `git config core.hooksPath .githooks`.

## Registro de IA

- Cada prompt se captura solo (hook `UserPromptSubmit` → `.claude/hooks/registrar-prompt.sh` → `.registro-ia/AAAA-MM-DD.jsonl`).
- **Ejecuta `/registro-ia` al cerrar cada hito**: sesión 1, prueba de concepto, brief y PRD, UX, arquitectura, tickets y entrega 1 (ya hechos); en adelante, cada épica, la entrega 2 y la entrega final. Si un hito se cierra sin haberla ejecutado, recuérdaselo a Francisco.
- `cleanupPeriodDays: 180` para conservar las transcripciones hasta la entrega final.

## Skills

- Propias: `/registro-ia [hito]` actualiza `Prompts.md`; `/revision-adversarial [rama base]` hace una revisión hostil del diff de la rama, en contexto aislado con Opus, y solo informa.
- Las de BMAD empiezan por `bmad-`. El punto de entrada es `/bmad-help`.
- BMAD se queda en la 6.12.4, la última estable. No se actualiza a la 7 (alfa, retira `bmad-create-epics-and-stories`) hasta que sea estable y pase la entrega final. Sus fallos conocidos se parchean desde `_bmad/custom/`, nunca editando `_bmad/` ni las skills. Hoy hay uno: `bmad-create-epics-and-stories` no encuentra el PRD ni la arquitectura en sus carpetas por ejecución (issues #2885 y #3189), y `_bmad/custom/bmad-create-epics-and-stories.toml` se los da.
