---
status: final
stepsCompleted: [1, 2, 3, 4]
inputDocuments:
  - _bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md
  - _bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md
  - docs/modelo-datos.md
  - docs/api.md
  - docs/openapi.yaml
  - _bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/DESIGN.md
  - _bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md
---

# Holdpoint: épicas e historias

## Visión general

Este documento desglosa en épicas e historias los requisitos del [PRD](prds/prd-holdpoint-2026-11-26/prd.md), la [arquitectura](architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md) y la UX ([DESIGN.md](ux-designs/ux-holdpoint-2026-11-27/DESIGN.md) y [EXPERIENCE.md](ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md)). El reparto en épicas es el del PRD, §7.1, y no se cambia aquí. Los términos son los del glosario del PRD.

## Inventario de requisitos

### Requisitos funcionales

Texto completo y consecuencias en el PRD, §4. Resumen:

- FR-1: Un usuario entra en el panel con su nombre y contraseña de prueba; con credenciales incorrectas no entra, y sin haber entrado la API rechaza toda operación del panel.
- FR-2: Permisos por rol (administrador, responsable, auditor), que se suman con varios roles; el auditor no ve ni puede aprobar o rechazar; el responsable no puede cambiar políticas.
- FR-3: El administrador registra un servidor (nombre, URL y, si la pide, credencial); si no conecta, no es MCP o trae un nombre de herramienta repetido o reservado, falla con el motivo y no guarda nada; la credencial nunca se muestra ni va al registro de eventos.
- FR-4: El administrador ve las herramientas con descripción, clasificación (regla de anotaciones) y política.
- FR-5: El administrador relee las herramientas: nuevas con política propuesta, retiradas que se conservan, reaparecidas con sus ajustes, clasificación recalculada respetando lo manual; conflicto de nombres → falla sin cambiar nada.
- FR-6: El administrador pone cada herramienta en permitir, bloquear o pedir aprobación; se aplica a las llamadas siguientes sin reiniciar.
- FR-7: Política propuesta según la clasificación: solo lectura → permitir; destructiva → pedir aprobación; normal → permitir (con supervisor); sin anotar → pedir aprobación.
- FR-8: El administrador corrige la clasificación; la política propuesta se recalcula salvo que sea manual.
- FR-9: El agente declara el objetivo con `declare_goal`; queda como primer evento; si lo vuelve a declarar, se registra el cambio y vale el último.
- FR-10: La pasarela identifica agente (credencial de prueba de la configuración) y sesión; sin credencial válida no ve herramientas; el panel muestra el nombre del agente.
- FR-11: Motor de decisión en orden: bloquear, solo lectura con permitir, supervisor, permitir, retener. Sesión sin objetivo → toda llamada que no sea de solo lectura se retiene.
- FR-12: Errores al agente con motivo (bloqueada, rechazada, caducada, servidor no disponible, error HTTP), marcados como error de herramienta.
- FR-13: Bandeja en tiempo real (< 2 s, sin recargar) con agente, sesión, objetivo, herramienta, argumentos ocultos, veredicto y tiempo restante.
- FR-14: Aprobar o rechazar (con motivo opcional); al aprobar, el agente recibe el resultado; al rechazar, el motivo o uno genérico; si dos deciden a la vez, vale la primera.
- FR-15: Permiso de sesión al aprobar: las siguientes llamadas a esa herramienta en la sesión se tratan como permitir, el supervisor sigue evaluando y no afecta a otras sesiones.
- FR-16: Caducidad a la espera máxima (5 min por defecto, configurable); el agente no corta antes por su propio límite (camino A, AD-5).
- FR-17: Si el agente abandona la espera, la llamada pasa a cancelada por el agente y ya no se puede aprobar.
- FR-18: El supervisor da «encaja» o «no encaja» con una explicación breve para cada llamada que no es de solo lectura; el veredicto acompaña a la llamada en la bandeja y el registro; se cumple SM-3.
- FR-19: Si el supervisor falla o no responde en 30 s, veredicto «no disponible» y la llamada se retiene.
- FR-20: Modo simulado determinista; el sistema funciona de extremo a extremo sin Ollama.
- FR-21: Se registra cada evento con fecha y hora y los argumentos sensibles ocultos; también las llamadas directas; `isError` normalizado.
- FR-22: Lista de sesiones con agente, objetivo, inicio, número de llamadas y porcentaje de llamadas retenidas; la implícita aparece como «Sin objetivo declarado».
- FR-23: Recorrer una sesión evento a evento con su resumen; la sesión de la demo se recorre entera.

### Requisitos no funcionales

- NFR-1: La pasarela es el único camino: el servidor de ejemplo solo es accesible desde la red de la pasarela (SM-2).
- NFR-2: Sin secretos en el repositorio (solo `.env.example`); las credenciales de los servidores no salen de la pasarela.
- NFR-3: Arranque en un paso con Docker Compose y datos de prueba, sin cuentas externas (SM-4).
- NFR-4: Funciona con Docker en Linux y en Windows con Docker Desktop.
- NFR-5: Panel y mensajes al agente en español, con los textos separados del código (transversal).

### Requisitos adicionales (arquitectura)

- Sin plantilla de inicio: estructura de repositorio del Structural Seed (`Holdpoint.sln`, `global.json`, `src/`, `tests/`, `db/`, `deploy/`, `.github/workflows/`).
- AD-1, AD-15 y Despliegue: servicios `gateway`, `bff`, `supervisor`, `panel`, `migrations`, `sample-server`, `postgres`, `redis` y `ollama` (perfil opcional); solo se publican `gateway:8080` (`/mcp`) y `panel:8081`; red `servers` solo para gateway y sample-server; `/internal` solo en `:8090`.
- AD-12 y AD-22: migraciones SQL en `db/migrations/` aplicadas por `Holdpoint.Data.Migrations` (DbUp, `schema_versions`), con roles `hp_gateway` y `hp_bff` y sus `GRANT` (AD-3); consultas en `db/queries/{gateway,bff}/`, un fichero por consulta, `SqlCatalog` y pruebas de que no hay SQL en el código.
- AD-9: `Holdpoint.Domain` con todos los enumerados, clasificación, política propuesta, transiciones de AD-4, ocultación y errores al agente; `enums.ts` generado y comprobado por prueba.
- AD-14: cookie para el panel (Data Protection en PostgreSQL), `Bearer` para los agentes, `X-Holdpoint-Service-Key` entre servicios; usuarios y agentes de prueba desde `.env.example`.
- AD-20: contrato OpenAPI generado desde el bff, hook `pre-commit` y prueba de contrato, con el primer endpoint.
- AD-21: bff en capas (Controllers, Presentation, Transformers, Services, Data).
- AD-23: panel en tres capas (`ui/`, `components/`, `pages/`), `tokens.css`, Storybook con el primer componente, ESLint de capas.
- AD-24: gitleaks en el hook y en CI sobre todo el historial; `.gitleaks.toml` con la regla `prueba-`.
- AD-2, AD-4, AD-5, AD-17 y AD-18: Redis como timbre, máquina de estados, espera con progreso, esperador único y arrendamiento (épica 3).
- AD-6: `holdpoint_session`, `SessionResolver` y sesión implícita (épica 3); supuestos de AD-5 y AD-6 a validar con Claude Code real en la primera historia de la épica 0.
- AD-8: supervisor sin estado, `POST /verdicts`, modos `Simulated` y `Ollama` (épica 4).
- AD-10: credenciales cifradas con AES-GCM en la gateway; alta atómica y plazos (épica 1).
- AD-11 y AD-13: ocultación a la entrada y registro de eventos de solo inserción (épica 3).
- Convención «Pruebas»: TDD con subagente aislado; humo en `tests/smoke/` para infraestructura; integración con Testcontainers (`Category=Integration`); E2E contra el compose (SM-1, SM-2), con una aprobación desde la Bandeja con Playwright; casos del supervisor en `tests/supervisor-cases`.
- CI en Linux y Windows (compilación y unitarias); solo Linux: integración, humo, E2E, Vitest, ESLint, Storybook, contrato, búsqueda de SQL y gitleaks.
- Servidor de ejemplo con cinco herramientas (`list_tasks`, `create_task`, `edit_task`, `archive_task`, `delete_task`) y unas 10 tareas con duplicados; `deploy/claude-code/` con `.mcp.json`, `CLAUDE.md` y `managed-settings.json` de ejemplo.

### Requisitos de diseño de UX

- UX-DR1: `tokens.css` con las tres capas de DESIGN.md (paleta `--paleta-*`, semánticos sin sufijo, modo oscuro con `prefers-color-scheme`); ningún valor literal en los componentes.
- UX-DR2: Primitivos de `ui/`: `Button`, `TextField`, `NumberField`, `Select`, `Badge`, `CodeBlock`, `Collapsible`, `Countdown`, `LiveIndicator`, `CounterBadge`, `SavedHint`, `EmptyState`, `ErrorState`, `Skeleton`, `AppShell`, `NavItem`. Cada uno entra con la primera historia que lo usa.
- UX-DR3: Componentes de dominio: `HeldCallRow`, `VerdictBadge`, `HeldCallStatusBadge`, `PolicySelect`, `ClassificationSelect`, `PolicyMark`, `ToolTable`, `ServerForm`, `SessionSummary`, `SessionTimeline`, `ArgumentsView`.
- UX-DR4: Fichero de textos con una clave por texto y función `t()` (NFR-5); errores del panel traducidos por `ErrorCode` y `{motivo}` por `ConnectionFailureReason`.
- UX-DR5: Navegación lateral por rol, pantalla inicial por rol (responsable > administrador > auditor), redirección a `/login` y vuelta a la ruta pedida; «No tienes permiso para ver esta pantalla.» en rutas de otro rol.
- UX-DR6: Estados comunes: vacío, cargando (esqueletos), error al cargar con «Reintentar», no existe.
- UX-DR7: Bandeja: orden por caducidad, urgente a 60 s, «Caducando…» en 0:00, «Resueltas» de los últimos 10 min, `?call={id}` resaltada «Desde el aviso», `409 already_resolved` según el estado real, indicador «En vivo»/«Reconectando» y recarga cada 15 s.
- UX-DR8: Notificaciones: título «({n}) {Pantalla} · Holdpoint», insignia en «Bandeja» y Notification API con permiso solo al pulsar «Activar avisos».
- UX-DR9: Interacciones: aprobar con un clic; rechazar con motivo opcional en línea (`Intro`/`Esc`); confirmación en línea de «Aprobar para toda la sesión», solo con objetivo.
- UX-DR10: Selectores de política y clasificación con guardado al cambiar, «✔ Guardado», vuelta al valor anterior si falla, marca «Propuesta»/«Manual».
- UX-DR11: Línea de tiempo de la sesión con los finales de llamada de EXPERIENCE.md, argumentos y respuesta plegables, eventos nuevos sin recargar en una sesión «En curso».
- UX-DR12: Accesibilidad WCAG 2.2 AA: estado sin depender del color, región `aria-live`, foco visible y gestionado, `aria-expanded`, selectores etiquetados, un `h1` por pantalla; todo con teclado.

### Mapa de cobertura de los FR

| Requisito | Épica | Qué cubre |
| --- | --- | --- |
| FR-1 | 0 | Entrar en el panel y rechazo sin sesión |
| FR-2 | 0 (mecanismo) y todas | Roles en la cookie y en el panel; cada épica exige el rol en sus operaciones y pantallas |
| FR-3 | 1 | Alta atómica del servidor y credencial cifrada |
| FR-4 | 1 | Herramientas con clasificación y política efectiva |
| FR-5 | 1 (efecto en el agente: 3) | Relectura de herramientas |
| FR-6 | 2 (efecto en el agente: 3) | Política manual |
| FR-7 | 1 (regla, en `Domain`) y 2 (marca «Propuesta» o «Manual»; el recálculo, recortado con FR-8) | Política propuesta |
| FR-8 | Recortado el 2026-12-25 (PRD, §7.4) | Corregir la clasificación |
| FR-9 | 3 | `declare_goal` y sesión declarada |
| FR-10 | 3 | Agente autenticado y sesión implícita |
| FR-11 | 3 | Motor de decisión |
| FR-12 | 3 | Errores al agente |
| FR-13 | 3 | Bandeja en tiempo real |
| FR-14 | 3 | Aprobar y rechazar |
| FR-15 | 3 | Permiso de sesión |
| FR-16 | 3 | Caducidad y espera máxima |
| FR-17 | 3 | Cancelación por el agente |
| FR-18 | 4 | Veredicto del supervisor |
| FR-19 | 3 (veredicto `Unavailable` hasta la épica 4) y 4 | Fallo del supervisor |
| FR-20 | 4 | Modo simulado |
| FR-21 | 3 | Registro de eventos con ocultación |
| FR-22 | 5 | Lista de sesiones |
| FR-23 | 5 | Recorrer una sesión |
| NFR-1 a NFR-4 | 0 | Aislamiento (SM-2), secretos, arranque en un paso (SM-4) y plataformas |
| NFR-5 | Todas | Español y textos fuera del código |

## Lista de épicas

Orden fijo: 0, 1, 3, 2, 4 y 5 (PRD, §7.1). Cada épica usa lo de las anteriores y no necesita las siguientes. La 3 va antes que la 2 (cambio del 2026-12-20): decide con la política propuesta de FR-7, y sus pruebas escriben los ajustes de `tool_settings`, que la historia 1.2 ya crea.

### Épica 0: Base

Quien evalúa arranca todo el sistema con un comando y entra en el panel con su rol; los supuestos de AD-5 y AD-6 quedan validados con Claude Code antes de construir la pasarela. Sin funcionalidad de negocio.
**Cubre:** FR-1, mecanismo de FR-2, NFR-1 (SM-2), NFR-2, NFR-3 (SM-4), NFR-4.

### Épica 1: Registrar un servidor

El administrador pone un servidor MCP detrás de la pasarela y ve sus herramientas con su clasificación y su política efectiva.
**Cubre:** FR-3, FR-4, FR-5.

### Épica 2: Políticas

El administrador decide qué puede hacer cada herramienta, partiendo de la propuesta según el riesgo.
**Cubre:** FR-6 y FR-7 (marca). FR-8, recortado el 2026-12-25.

### Épica 3: Aprobación en tiempo real

El agente usa las herramientas a través de la pasarela; las llamadas que lo requieren quedan retenidas y el responsable las decide en la Bandeja mientras el agente espera. Todo queda registrado.
**Cubre:** FR-9 a FR-17, FR-21 y el agente con guion fijo de SM-1.

### Épica 4: Supervisor de intención

Cada llamada que no es de solo lectura pasa por un supervisor que dice si encaja con el objetivo.
**Cubre:** FR-18, FR-19, FR-20, SM-3 y SM-C1.

### Épica 5: Reproducir una sesión

El auditor recorre una sesión en orden y ve qué hizo el agente, qué se decidió y quién lo decidió.
**Cubre:** FR-22, FR-23 (SM-5).

## Convenciones de las historias

- **Cabecera de cada historia.** `Milestone` (hito de GitHub según el corte del PRD, §7.1), `Covers` (FR, NFR y métricas), `AD` (decisiones de arquitectura que la gobiernan) y `Layers` (capas que toca: un ticket por capa). Las historias de infraestructura llevan la capa Backend.
- **Criterios.** Numerados AC-1, AC-2… en cada historia, con Given/When/Then. Cada criterio es una prueba (TDD con subagente aislado, convención «Pruebas» de la arquitectura); en infraestructura, una comprobación de humo en `tests/smoke/`. La historia 0.1 y la medición de la 4.3 son comprobaciones manuales con su informe, fuera del ciclo TDD.
- **FR-2 en cada épica.** Toda historia con operaciones de la API o pantallas tiene un criterio de rol: sin el rol, la API responde `403 forbidden` y la pantalla no aparece en la navegación.
- **NFR-5 en cada épica.** Todo texto nuevo del panel va en el fichero de textos, y todo mensaje al agente, en los textos de `Holdpoint.Domain`. La prueba de claves de `t()` de la historia 0.5 lo vigila en todas las historias siguientes.
- **Tablas.** Cada historia crea con una migración nueva solo las tablas que necesita (AD-12, AD-22).
- **Componentes.** Cada primitivo y componente de AD-23 entra con la primera historia que lo usa, con su historia de Storybook y sus pruebas. Desde el 2026-12-25 (recorte del PRD, §7.4), sin una historia de Storybook por cada estado: basta una por componente con sus variantes principales.

## Épica 0: Base

Quien evalúa arranca todo el sistema con un comando y entra en el panel con su rol; los supuestos de AD-5 y AD-6 quedan validados con Claude Code antes de construir la pasarela. Sin funcionalidad de negocio.

### Story 0.1: Validar los supuestos de AD-5 y AD-6 con Claude Code

**Milestone:** Entrega 2 · **Covers:** PRD §10 (supuestos 1 y 2) · **AD:** AD-5, AD-6 · **Layers:** Backend · **Tipo:** comprobación manual con informe, fuera del ciclo TDD

As a responsable técnico del proyecto,
I want comprobar con Claude Code real que pasa `holdpoint_session` y que el progreso evita su límite de 60 s,
So that la pasarela se construye sobre supuestos comprobados y no solo sobre lo observado en la prueba de concepto.

**Acceptance Criteria:**

- **AC-1.** **Given** un servidor MCP de prueba sin estado (revisión 2026-07-28, a partir de `poc/pasarela`) que ofrece `declare_goal` y añade `holdpoint_session` al esquema de sus herramientas, y un `CLAUDE.md` con la instrucción de la arquitectura (Despliegue, «Claude Code») **When** Claude Code hace una tarea de al menos 10 llamadas **Then** el informe anota cuántas llevan el identificador que devolvió `declare_goal` (el supuesto se cumple si lo llevan todas).
- **AC-2.** **Given** una herramienta que espera 5 minutos y envía `notifications/progress` cada 10 s **When** Claude Code la llama sin cambiar `MCP_TOOL_TIMEOUT` **Then** el informe anota si envía `progressToken` y si la llamada llega a su resultado pasados los 60 s.
- **AC-3.** **Given** la misma herramienta **When** la persona cancela la llamada en Claude Code **Then** el informe anota qué llega a la pasarela: `notifications/cancelled`, la petición abortada o nada.
- **AC-4.** **Given** la misma herramienta **When** la espera pasa de 120 s **Then** el informe anota qué hace Claude Code al pasar a segundo plano y si la llamada sigue abierta.
- **AC-5.** **Given** los resultados **When** se cierra el informe en `docs/validaciones/validacion-ad5-ad6.md` **Then** concluye para cada supuesto «se mantiene» o «se aplica la contingencia» de la arquitectura (Deferred); una contingencia se lleva a Francisco antes de empezar la épica 3, sin cambiar la arquitectura en esta historia.

### Story 0.2: Solución, Holdpoint.Domain e integración continua

**Milestone:** Entrega 2 · **Covers:** NFR-2, NFR-4 · **AD:** AD-9, AD-24, convención «Pruebas» · **Layers:** Backend

As a desarrollador de Holdpoint,
I want la solución .NET con `Holdpoint.Domain` y una CI que compila, prueba y busca secretos en Linux y Windows,
So that cada historia siguiente parte de una base que compila y de una única definición de los enumerados.

**Acceptance Criteria:**

- **AC-1.** **Given** un clon limpio **When** se ejecuta `dotnet build Holdpoint.sln` con el SDK de `global.json` (10.0.404) **Then** compila sin errores y `dotnet test` ejecuta las pruebas con Microsoft Testing Platform y xUnit v3.
- **AC-2.** **Given** `Holdpoint.Domain` **When** se ejecutan sus pruebas **Then** cada enumerado de [docs/modelo-datos.md](../../docs/modelo-datos.md#enumerados) y de [docs/api.md](../../docs/api.md#códigos-de-error) (`ErrorCode`, `ConnectionFailureReason`) existe con el valor explícito de cada número de su tabla.
- **AC-3.** **Given** los enumerados de `Holdpoint.Domain` **When** `src/panel/src/domain/enums.ts` no coincide con ellos **Then** la prueba de `Holdpoint.Domain.Tests` falla, y con `HP_UPDATE_ENUMS=1` lo reescribe.
- **AC-4.** **Given** el ensamblado `Holdpoint.Domain` **When** una prueba recorre sus referencias **Then** no referencia ningún paquete ni proyecto de infraestructura (ASP.NET Core, Npgsql, Dapper, Redis, MCP).
- **AC-5.** **Given** un push **When** se ejecuta el workflow de `.github/workflows/` **Then** compila y ejecuta las pruebas unitarias en Linux y en Windows, y falla si alguna falla.
- **AC-6.** **Given** un push **When** se ejecuta el workflow **Then** gitleaks recorre todo el historial y falla si encuentra un secreto; `.gitleaks.toml` solo excluye los valores que empiezan por `prueba-`.

### Story 0.3: Arranque en un paso con PostgreSQL y migraciones

**Milestone:** Entrega 2 · **Covers:** NFR-2, NFR-3 (SM-4), NFR-4 · **AD:** AD-3, AD-12, AD-15, AD-22, AD-24, Despliegue · **Layers:** BD, Backend

As a persona que evalúa Holdpoint,
I want arrancarlo con una copia de `.env.example` y `docker compose up`,
So that lo pruebo sin pedir ayuda ni crear cuentas.

**Acceptance Criteria:**

- **AC-1.** **Given** un clon limpio y la copia de `.env.example` **When** se ejecuta `docker compose up -d` desde la raíz **Then** `postgres` queda sano y `migrations` termina con código 0 (humo).
- **AC-2.** **Given** la primera migración **When** se aplica **Then** crea los roles `hp_gateway` y `hp_bff` con las contraseñas de `HP_GATEWAY_DB_PASSWORD` y `HP_BFF_DB_PASSWORD`, pasadas como variables de DbUp, y cada rol puede conectarse; ninguna contraseña está escrita en `db/`.
- **AC-3.** **Given** las migraciones aplicadas **When** `migrations` se ejecuta otra vez **Then** no aplica nada, y `public.schema_versions` registra cada fichero una sola vez.
- **AC-4.** **Given** un volumen `pgdata` nuevo **When** arranca `postgres` **Then** la base de datos usa UTF8 y el proveedor ICU con `und`.
- **AC-5.** **Given** datos en la base **When** se ejecutan `docker compose down` y `docker compose up -d` **Then** los datos siguen ahí.
- **AC-6.** **Given** `docker compose config` **When** el humo lo recorre **Then** ningún servicio publica puertos salvo `gateway:8080` y `panel:8081`, y ninguno monta carpetas del proyecto.
- **AC-7.** **Given** `.env.example` **When** el humo lo recorre **Then** toda variable secreta de la tabla de la arquitectura tiene un valor que empieza por `prueba-`, y el fichero de entorno local está en `.gitignore`.
- **AC-8.** **Given** CI en Linux **When** se ejecuta **Then** corre todos los scripts de `tests/smoke/` contra el compose y falla si alguno falla.

### Story 0.4: Servidor de ejemplo detrás de la pasarela

**Milestone:** Entrega 2 · **Covers:** NFR-1 (SM-2) · **AD:** AD-10, AD-15, AD-16, Despliegue · **Layers:** Backend

As a persona que evalúa Holdpoint,
I want un gestor de tareas de ejemplo que solo es accesible desde la red de la pasarela,
So that la demo tiene un servidor MCP real y nadie puede saltarse la pasarela.

**Acceptance Criteria:**

- **AC-1.** **Given** `sample-server` en marcha **When** se pide `tools/list` con el token correcto **Then** devuelve `list_tasks`, `create_task`, `edit_task`, `archive_task` y `delete_task` con las anotaciones de la tabla de la arquitectura y descripciones en español.
- **AC-2.** **Given** un `sample-server` recién arrancado **When** se llama a `list_tasks` **Then** devuelve unas 10 tareas, con al menos dos pares de duplicadas.
- **AC-3.** **Given** una petición sin `Authorization: Bearer` igual a `HP_SAMPLE_SERVER_TOKEN` **When** llega a `sample-server` **Then** responde `401`.
- **AC-4.** **Given** las tareas de partida **When** se llaman `create_task`, `edit_task` (con `due_date`), `archive_task` y `delete_task` **Then** cada una cambia las tareas en memoria y `list_tasks` lo refleja.
- **AC-5.** **Given** el compose en marcha **When** se intenta llegar a `sample-server` desde el host y desde un contenedor fuera de la red `servers` **Then** las dos llamadas fallan (prueba de seguridad de SM-2).

### Story 0.5: Entrar en el panel

**Milestone:** Entrega 2 · **Covers:** FR-1, NFR-5 · **AD:** AD-14, AD-15, AD-16, AD-20, AD-21, AD-22, AD-23 · **Layers:** BD, Backend, Frontend

As a usuario de Holdpoint (Lucía, Jorge),
I want entrar en el panel con mi usuario y contraseña de prueba,
So that trabajo con los permisos de mis roles.

**Acceptance Criteria:**

- **AC-1.** **Given** los usuarios de prueba de `.env.example` **When** se hace `POST /api/auth/login` con credenciales correctas **Then** responde `200 { username, displayName, roles }` y una cookie `HttpOnly` con `SameSite=Strict`.
- **AC-2.** **Given** una contraseña o un usuario incorrectos **When** se intenta entrar **Then** la API responde `401 invalid_credentials` y el panel muestra «Usuario o contraseña incorrectos.», vacía la contraseña, conserva el usuario y no dice cuál falla.
- **AC-3.** **Given** un navegador sin sesión **When** pide cualquier operación de `/api` salvo `login` **Then** la API responde `401 unauthenticated`, y el panel lleva a `/login` y, al entrar, vuelve a la ruta pedida.
- **AC-4.** **Given** un usuario dentro **When** hace `POST /api/auth/logout` **Then** responde `204` y la cookie deja de valer.
- **AC-5.** **Given** una cookie emitida **When** se reinicia el bff **Then** la cookie sigue valiendo, porque las claves de Data Protection están en `data_protection_keys`, con su `IXmlRepository` y sus consultas de `db/queries/bff/`.
- **AC-6.** **Given** el compose **When** se abre `http://localhost:8081` **Then** nginx sirve el panel con *fallback* a `index.html` y hace de proxy de `/api` y `/hubs` hacia el bff, en el mismo origen.
- **AC-7.** **Given** los componentes del panel **When** se ejecutan las pruebas **Then** fallan si un texto de la interfaz no sale del fichero de textos con `t()` o si una clave usada no existe en él (NFR-5).
- **AC-8.** **Given** `tokens.css` con las tres capas de DESIGN.md **When** se comprueban los CSS de `ui/`, `components/` y `pages/` **Then** ninguno usa un color, tamaño o espaciado literal, ni `--paleta-*` ni un nombre `-oscuro`.
- **AC-9.** **Given** la pantalla Entrar y sus primitivos (`Button`, `TextField`) **When** CI compila Storybook **Then** cada estado tiene su historia en modo claro y oscuro con el complemento de accesibilidad, y ESLint aplica la regla de capas de AD-23.
- **AC-10.** **Given** el bff **When** se compila **Then** escribe `docs/openapi.yaml`, que sustituye al escrito a mano (el objetivo queda en `docs/openapi-objetivo.yaml`); la prueba de contrato falla si difiere del fichero, y el hook `pre-commit` rechaza un commit que cambia el bff o `Domain` con `docs/openapi.yaml` cambiado sin añadir (AD-20).
- **AC-11.** **Given** el bff **When** una prueba busca SQL en los literales de C# y compara su catálogo con `db/queries/bff/` **Then** no hay SQL en el código, cada fichero se usa y cada nombre usado existe (AD-22).
- **AC-12.** **Given** el bff en marcha **When** escribe logs **Then** son JSON de Serilog a la salida estándar y a ficheros diarios en el volumen `logs`, con retención de 30 días, sin cuerpos de petición.
- **AC-13.** **Given** el compose **When** arranca **Then** `bff` espera a que `migrations` termine (`service_completed_successfully`) y el humo lo comprueba en `docker compose config`.

### Story 0.6: Navegar según mis roles

**Milestone:** Entrega 2 · **Covers:** FR-2 (mecanismo), NFR-5 · **AD:** AD-14, AD-21, AD-23 · **Layers:** Backend, Frontend

As a usuario con uno o varios roles,
I want ver solo las pantallas de mis roles y empezar en la que me toca,
So that no me encuentro acciones que no puedo usar.

**Acceptance Criteria:**

- **AC-1.** **Given** los controllers del bff **When** una prueba recorre todos los endpoints **Then** falla si alguno, salvo `POST /api/auth/login`, no declara los roles que exige.
- **AC-2.** **Given** un usuario sin el rol que exige un endpoint **When** lo llama **Then** recibe `403 forbidden`.
- **AC-3.** **Given** un usuario con varios roles **When** entra **Then** sus claims tienen todos sus roles y sus permisos se suman.
- **AC-4.** **Given** cada rol **When** el usuario entra **Then** la navegación muestra solo las pantallas de la tabla «Roles y permisos en la UI» de EXPERIENCE.md, con su `displayName`, sus roles («Administración · Responsable · Auditoría») y «Salir».
- **AC-5.** **Given** un usuario **When** entra sin ruta pedida **Then** llega a la pantalla inicial de su rol, con el orden responsable > administrador > auditor.
- **AC-6.** **Given** un usuario **When** escribe la URL de una pantalla de otro rol **Then** ve «No tienes permiso para ver esta pantalla.» con un enlace a su pantalla inicial.
- **AC-7.** **Given** cualquier pantalla **When** se muestra **Then** tiene un único `h1` con su nombre, y el título de la pestaña es «{Pantalla} · Holdpoint».

### Story 0.7: Configuración de ejemplo de Claude Code

**Milestone:** Entrega final · **Covers:** PRD §7.1 (`managed-settings.json` de ejemplo), NFR-2 · **AD:** AD-6, AD-24, Despliegue · **Layers:** Backend

As a administrador que pone Claude Code detrás de Holdpoint,
I want ficheros de ejemplo para conectar Claude Code a la pasarela,
So that el agente usa las herramientas MCP solo a través de ella.

**Acceptance Criteria:**

- **AC-1.** **Given** `deploy/claude-code/.mcp.json` **When** el humo lo lee **Then** apunta a `http://localhost:8080/mcp` y la cabecera usa `Bearer ${HP_AGENT_TOKEN}`, sin ningún token escrito.
- **AC-2.** **Given** `deploy/claude-code/managed-settings.json` **When** el humo lo valida **Then** es JSON válido y solo permite el servidor MCP de Holdpoint, y la documentación da su ruta en Linux y en Windows.
- **AC-3.** **Given** `deploy/claude-code/CLAUDE.md` **When** el humo lo lee **Then** contiene la instrucción «Al empezar una tarea, declara tu objetivo con `declare_goal` y pasa el identificador que devuelve en cada llamada».

## Épica 1: Registrar un servidor

El administrador pone un servidor MCP detrás de la pasarela y ve sus herramientas con su clasificación y su política efectiva.

### Story 1.1: Registrar un servidor

**Milestone:** Entrega 2 · **Covers:** FR-3, FR-4 (clasificación), FR-2, NFR-1, NFR-2 · **AD:** AD-3, AD-9, AD-10, AD-14, AD-15, AD-19, AD-21, AD-22 · **Layers:** BD, Backend, Frontend

As a administrador (Lucía),
I want registrar un servidor MCP con su nombre, URL y, si la pide, credencial,
So that la pasarela lo conoce y es la única que guarda su credencial.

**Acceptance Criteria:**

- **AC-1.** **Given** `sample-server` en marcha **When** el administrador registra «Gestor de tareas» con `http://sample-server:8080/mcp` y su token **Then** el bff responde `201 Server` con sus cinco herramientas y `hasCredential: true`, sin la credencial, y el panel lleva a `/servers/{id}`.
- **AC-2.** **Given** una URL que no responde en 10 s, rechaza la conexión o no resuelve **When** se registra **Then** responde `422 server_unreachable` con su `reason`, no guarda nada en `servers` ni en `tools`, y el panel muestra «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.», conserva el nombre y la URL y vacía la credencial.
- **AC-3.** **Given** un servidor que responde `401` o `403` a la credencial **When** se registra **Then** responde `422 server_credential_rejected`, sin `reason`, no guarda nada y el panel muestra «El servidor no aceptó la credencial. No se ha guardado nada.» o, si no se indicó ninguna, «El servidor pide una credencial. No se ha guardado nada.».
- **AC-4.** **Given** un servidor que responde, pero no como MCP **When** se registra **Then** responde `422 not_an_mcp_server` con `reason` 6 (`protocol`) y no guarda nada.
- **AC-5.** **Given** un servidor con una herramienta que ya ofrece otro servidor activo, o llamada `declare_goal` **When** se registra **Then** responde `409 tool_conflict` y no guarda nada.
- **AC-6.** **Given** un servidor ya registrado como «Gestor de tareas» **When** se registra otro como «gestor de TAREAS» o con otra tilde **Then** responde `409 server_name_taken` y el panel lo dice junto al nombre.
- **AC-7.** **Given** un alta correcta con credencial **When** se lee `servers` **Then** la credencial está cifrada con AES-GCM en `credential_encrypted`, `hp_bff` no puede leer esa columna, y la credencial no aparece en ninguna respuesta ni en los logs del bff y de la gateway.
- **AC-8.** **Given** un alta **When** la gateway conecta con el servidor **Then** le presenta la credencial como `Authorization: Bearer <credencial>`; sin credencial, no envía esa cabecera.
- **AC-9.** **Given** la gateway parada o sin respuesta en 30 s **When** se registra un servidor **Then** el bff responde `503 gateway_unavailable` y el panel muestra «No se pudo llegar a la pasarela. No se ha guardado nada.».
- **AC-10.** **Given** el formulario de alta **When** falta un campo o uno supera su longitud (100, 2048, 4096) **Then** la API responde `400 invalid_request`; en el panel, «Registrar» solo se activa con los tres campos y muestra «Conectando…» mientras espera.
- **AC-11.** **Given** servidores registrados **When** el administrador abre `/servers` **Then** ve nombre, URL, número de herramientas activas y «Última lectura», sin la credencial; sin servidores, «Todavía no hay servidores. Registra el primero.».
- **AC-12.** **Given** la gateway **When** se llama a `/internal/servers` desde fuera de la red `internal` o sin `X-Holdpoint-Service-Key` **Then** no responde desde fuera y responde `401` sin la clave (completa SM-2).
- **AC-13.** **Given** un usuario sin el rol de administrador **When** llama a `/api/servers` o abre `/servers` **Then** recibe `403` y Servidores no aparece en su navegación (FR-2).
- **AC-14.** **Given** `POST /api/servers` implementado **When** se compara el documento generado con `docs/openapi-objetivo.yaml` **Then** coinciden en ese endpoint (ruta, cuerpo, respuestas y errores), o cada diferencia está resuelta a conciencia en el código o en el objetivo (AD-20).
- **AC-15.** **Given** la gateway **When** una prueba busca SQL en los literales de C# y compara su catálogo con `db/queries/gateway/` **Then** no hay SQL en el código, cada fichero se usa y cada nombre usado existe (AD-22).
- **AC-16.** **Given** la gateway en marcha **When** escribe logs **Then** son JSON de Serilog a la salida estándar y a ficheros diarios en el volumen `logs`, sin cuerpos de petición ni credenciales.
- **AC-17.** **Given** el compose **When** arranca **Then** `gateway` espera a que `migrations` termine (`service_completed_successfully`) y el humo lo comprueba en `docker compose config`.
- **AC-18.** **Given** las pruebas de integración de los repositorios de la gateway y el bff, marcadas con `Category=Integration` **When** se ejecuta CI **Then** corren en Linux contra PostgreSQL real con Testcontainers, y en Windows se excluyen por su trait.
- **AC-19.** **Given** una herramienta sin `readOnlyHint` ni `destructiveHint` **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Unannotated`.
- **AC-20.** **Given** una herramienta con `readOnlyHint: true` **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `ReadOnly`.
- **AC-21.** **Given** una herramienta con `readOnlyHint: false` y `destructiveHint: false` explícito **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Normal`.
- **AC-22.** **Given** cualquier otra combinación (por ejemplo, solo `readOnlyHint: false`, o `destructiveHint: true`) **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Destructive`.

### Story 1.2: Ver las herramientas de un servidor

**Milestone:** Entrega 2 · **Covers:** FR-4, FR-7 (regla), FR-2 · **AD:** AD-3, AD-7, AD-9, AD-21, AD-23 · **Layers:** BD, Backend, Frontend

Esta historia crea `tool_settings` (vacía), porque la política efectiva ya la lee y la relectura de la 1.3 la respeta; la escriben las historias de la épica 2.

As a administrador (Lucía),
I want ver las herramientas de un servidor con su descripción, su clasificación y su política,
So that sé qué riesgo declara cada una y qué le pasará al agente.

**Acceptance Criteria:**

- **AC-1.** **Given** cada clasificación **When** `Domain.ProposedPolicy` la evalúa **Then** solo lectura → permitir, destructiva → pedir aprobación, normal → permitir y sin anotar → pedir aprobación (FR-7).
- **AC-2.** **Given** un servidor registrado **When** se pide `GET /api/servers/{id}` **Then** devuelve sus herramientas activas con `description`, `classification`, `classificationSource` y la política efectiva con `policySource` (`Proposed` mientras no haya ajustes).
- **AC-3.** **Given** el servidor de ejemplo **When** el administrador abre `/servers/{id}` **Then** ve `list_tasks` «solo lectura · permitir · Propuesta», `delete_task` «destructiva · pedir aprobación · Propuesta» y `edit_task` «sin anotar · pedir aprobación · Propuesta», y «Credencial guardada» sin el valor; en un servidor registrado sin ella, «Sin credencial».
- **AC-4.** **Given** un `id` que no existe **When** se abre el servidor **Then** la API responde `404 server_not_found` y el panel muestra «No existe este servidor» con enlace a la lista.
- **AC-5.** **Given** un usuario sin el rol de administrador **When** pide el servidor **Then** recibe `403` (FR-2).

### Story 1.3: Volver a leer las herramientas

**Al final de la cola de su épica** (2026-12-25, nuevas fechas de LIDR): se hace si da tiempo; si no, pasa a las líneas futuras del PRD (§7.3).

**Milestone:** Entrega 2 · **Covers:** FR-5, FR-2 · **AD:** AD-3, AD-10, AD-19 · **Layers:** Backend, Frontend

As a administrador (Lucía),
I want pedir que la pasarela vuelva a leer las herramientas de un servidor,
So that la pasarela ofrece lo que el servidor ofrece hoy sin perder mis ajustes ni el historial.

**Acceptance Criteria:**

- **AC-1.** **Given** un servidor que ahora ofrece una herramienta nueva **When** se relee **Then** se inserta sin ajustes, aparece con su política propuesta y va en `added`.
- **AC-2.** **Given** un servidor que ya no ofrece una herramienta **When** se relee **Then** queda con `is_active = false` y `retired_at`, sale de la tabla del panel, se conserva su fila y va en `retired`.
- **AC-3.** **Given** una herramienta retirada con fila en `tool_settings` **When** reaparece en una relectura **Then** se reactiva con sus ajustes y va en `added`.
- **AC-4.** **Given** una herramienta cuyas anotaciones cambian **When** se relee **Then** se recalcula su clasificación derivada, va en `changed` y `tool_settings` se respeta.
- **AC-5.** **Given** una relectura que trae un nombre ofrecido por otro servidor o reservado **When** se pide **Then** responde `409 tool_conflict`, no cambia nada y `tools_read_at` sigue igual.
- **AC-6.** **Given** un servidor que no responde, o que ya no acepta la credencial (o empieza a pedirla) **When** se relee **Then** responde `422` (`server_unreachable` con su `reason`, o `server_credential_rejected`), no cambia nada y el panel dice «No se ha cambiado nada.».
- **AC-7.** **Given** una relectura correcta **When** termina **Then** `servers.tools_read_at` se actualiza en la misma transacción y el panel resume «{n} nuevas, {n} retiradas, {n} cambiadas» con solo las partes que no son cero, o «Sin cambios».
- **AC-8.** **Given** un usuario sin el rol de administrador **When** pide `POST /api/servers/{id}/refresh` **Then** recibe `403` (FR-2).

## Épica 2: Políticas

El administrador decide qué puede hacer cada herramienta, partiendo de la propuesta según el riesgo.

### Story 2.1: Cambiar la política de una herramienta

**Milestone:** Entrega final · **Covers:** FR-6, FR-2 · **AD:** AD-3, AD-7, AD-21, AD-23 · **Layers:** Backend, Frontend

As a administrador (Lucía),
I want poner cada herramienta en permitir, bloquear o pedir aprobación,
So that decido qué puede hacer el agente con ella.

**Acceptance Criteria:**

- **AC-1.** **Given** una herramienta activa **When** el administrador hace `PUT /api/tools/{id}/policy` con una política **Then** responde `Tool` con esa política y `policySource` `Manual`, y `tool_settings` guarda `policy_override` y su `displayName` en `updated_by`.
- **AC-2.** **Given** la pantalla del servidor **When** el administrador cambia el selector de política **Then** se guarda sin botón, aparece «✔ Guardado» unos segundos, se anuncia, y la marca pasa a «Manual».
- **AC-3.** **Given** un cambio que falla **When** la API responde con error **Then** el selector vuelve al valor anterior con el error al lado; si la herramienta está retirada, `404 tool_not_found` y «Esta herramienta ya no existe. Vuelve a leer las herramientas.».
- **AC-4.** **Given** un cuerpo sin política, con `null` o con un valor fuera del enumerado **When** se envía **Then** responde `400 invalid_request`.
- **AC-5.** **Given** un usuario solo con el rol de responsable **When** intenta cambiar una política **Then** la API responde `403` y no ve los selectores (FR-2).
- **AC-6.** **Given** cada selector **When** lo lee un lector de pantalla **Then** se etiqueta con su herramienta («Política de delete_task»).

### Story 2.2: Corregir la clasificación de una herramienta

**Recortada el 2026-12-25** (PRD, §7.4, paso 3): FR-8 pasa a las líneas futuras. Se conserva como referencia; su Issue se cierra como no planificado.

**Milestone:** Entrega final · **Covers:** FR-8, FR-7 (recálculo), FR-2 · **AD:** AD-7, AD-9 · **Layers:** Backend, Frontend

As a administrador (Lucía),
I want corregir la clasificación de una herramienta,
So that la política propuesta se ajusta al riesgo real sin tocarla a mano.

**Acceptance Criteria:**

- **AC-1.** **Given** una herramienta **When** el administrador hace `PUT /api/tools/{id}/classification` **Then** responde `Tool` con esa clasificación y `classificationSource` `Manual`.
- **AC-2.** **Given** `edit_task` sin anotar con política «Propuesta» **When** se clasifica como normal **Then** su política pasa sola a permitir y sigue «Propuesta» (UJ-1).
- **AC-3.** **Given** una herramienta con política «Manual» **When** se cambia su clasificación **Then** la política no cambia.
- **AC-4.** **Given** una herramienta clasificada a mano **When** se releen las herramientas del servidor **Then** conserva la clasificación manual (basta con clasificarla una vez).
- **AC-5.** **Given** un cuerpo inválido, una herramienta retirada o un usuario sin el rol de administrador **When** se envía **Then** responde `400`, `404 tool_not_found` o `403`, y el selector vuelve al valor anterior.

## Épica 3: Aprobación en tiempo real

El agente usa las herramientas a través de la pasarela; las llamadas que lo requieren quedan retenidas y el responsable las decide en la Bandeja mientras el agente espera. Todo queda registrado. Hasta la épica 4 no hay supervisor: el veredicto es «no disponible» y toda llamada que no sea de solo lectura con permitir queda retenida (PRD, §7.1).

### Story 3.1: Conectar un agente y declarar el objetivo

**Milestone:** Entrega final · **Covers:** FR-9, FR-10, FR-5 (efecto en el agente), NFR-5 · **AD:** AD-6, AD-7, AD-13, AD-14, AD-19 · **Layers:** BD, Backend

As a agente (Claude Code),
I want conectarme a la pasarela con mi credencial y declarar el objetivo de mi sesión,
So that uso las herramientas de los servidores registrados dentro de una sesión con objetivo.

**Acceptance Criteria:**

- **AC-1.** **Given** un agente sin `Bearer` válido **When** llama a `/mcp` **Then** recibe `401` y no ve ninguna herramienta.
- **AC-2.** **Given** un agente de `HP_AGENTS__n__*` **When** pide `tools/list` **Then** recibe las herramientas activas de todos los servidores (también las bloqueadas, sin las retiradas) y `declare_goal`, y cada una lleva el argumento `holdpoint_session` en su esquema.
- **AC-3.** **Given** un agente **When** llama a `declare_goal` sin identificador **Then** se crea una sesión `Declared` con su `agent_name`, recibe «Objetivo registrado. Identificador de sesión: {id}» y el primer evento de la sesión es `GoalDeclared` con `previousGoal` nulo.
- **AC-4.** **Given** una sesión `Declared` del mismo agente **When** vuelve a llamar a `declare_goal` con su identificador **Then** cambia `current_goal` y se inserta `GoalDeclared` con `previousGoal`.
- **AC-5.** **Given** un identificador desconocido, de otro agente o de una sesión implícita **When** se llama a `declare_goal` **Then** se crea una sesión `Declared` nueva.
- **AC-6.** **Given** un `goal` vacío, solo con espacios o de más de 1000 caracteres **When** se llama a `declare_goal` **Then** recibe el error JSON-RPC `-32602`.
- **AC-7.** **Given** una llamada sin `holdpoint_session`, con uno desconocido o con uno de otro agente **When** `SessionResolver` la resuelve **Then** va a la sesión implícita del agente, que se crea la primera vez y es única por agente.
- **AC-8.** **Given** la gateway **When** recibe `initialize`, `ping`, `resources/list` o `tools/call` de una herramienta desconocida o retirada **Then** declara solo la capacidad `tools`, responde `ping`, responde `-32601`, y responde `-32602` «Herramienta desconocida» sin crear fila en `tool_calls`.
- **AC-9.** **Given** `declare_goal` **When** se atiende **Then** actualiza `last_activity_at` y no pasa por el motor ni se reenvía.

### Story 3.2: Decidir cada llamada y registrarla

**Milestone:** Entrega final · **Covers:** FR-11, FR-12, FR-21, FR-6 (efecto en el agente) · **AD:** AD-7, AD-9, AD-11, AD-13, AD-17, AD-18 · **Layers:** BD, Backend

Aquí el motor devuelve la decisión «retener» y se prueba en `Gateway.Core`; qué hace la gateway con una llamada retenida es la historia 3.3.

As a responsable (Lucía),
I want que la pasarela decida cada llamada con la política de su herramienta y lo registre todo,
So that ninguna herramienta bloqueada recibe una llamada y puedo reconstruir después qué pasó.

**Acceptance Criteria:**

- **AC-1.** **Given** una herramienta con política bloquear **When** el agente la llama **Then** el servidor no recibe nada, el agente recibe `isError: true` con «Bloqueada por política: la herramienta {tool} está bloqueada.», `outcome` es `Blocked` y se insertan `CallReceived`, `PolicyApplied`, `VerdictIssued` (`skipReason` `Blocked`) y `ErrorReturned` (`code` 14).
- **AC-2.** **Given** una herramienta de solo lectura con política permitir **When** el agente la llama **Then** pasa directa sin supervisor, el agente recibe el resultado, `outcome` es `Forwarded` y se insertan `VerdictIssued` (`skipReason` `ReadOnly`) y `ToolResponded`.
- **AC-3.** **Given** el motor de `Gateway.Core` con un puerto de supervisor simulado **When** evalúa una llamada que no es de solo lectura **Then** aplica el orden de AD-7: permitir con «encaja» → reenviar; permitir con «no encaja» o «no disponible» → retener; pedir aprobación → retener (prueba unitaria sin E/S).
- **AC-4.** **Given** una sesión implícita **When** el agente llama a una herramienta que no es de solo lectura **Then** el motor retiene sin llamar al supervisor, con veredicto `Unavailable` y «Sin objetivo declarado».
- **AC-5.** **Given** que aún no existe el supervisor (hasta la épica 4) **When** el motor llega al paso 3 **Then** el veredicto es `Unavailable` y la decisión es retener (PRD, §7.1).
- **AC-6.** **Given** un cambio de política en `tool_settings` **When** llega la siguiente llamada **Then** se aplica sin reiniciar, porque herramienta, ajustes, permiso, objetivo y espera máxima se leen en una sola sentencia sin caché (FR-6).
- **AC-7.** **Given** argumentos con `password`, `token`, `secret` o `api_key` en cualquier nivel y con cualquier mayúscula **When** llega la llamada **Then** se guardan, se registran y se muestran como `"••••••"`, el servidor recibe los originales y `holdpoint_session` se retira antes de reenviar y no se guarda.
- **AC-8.** **Given** un reenvío que recibe un HTTP que no es 2xx **When** termina **Then** el agente recibe «Error del servidor: {server} respondió con HTTP {status}.», `outcome` es `ServerUnavailable` y `ErrorReturned` lleva el `code` 21.
- **AC-9.** **Given** un reenvío con fallo de conexión, una respuesta que no es un `CallToolResult` o más de `HP_GATEWAY_SERVER_TIMEOUT_SECONDS` **When** termina **Then** el agente recibe «Servidor no disponible: no se pudo llegar a {server}.» y `ErrorReturned` lleva el `code` 18.
- **AC-10.** **Given** una respuesta del servidor sin `isError` **When** se registra **Then** `ToolResponded` guarda `isError: false`; con `isError: true`, el agente lo recibe tal cual.
- **AC-11.** **Given** un cliente que envía `progressToken` **When** la llamada espera al servidor **Then** recibe `notifications/progress` cada 10 s desde que llegó.
- **AC-12.** **Given** cualquier `tools/call` **When** se recibe **Then** actualiza `last_activity_at`, fija `tool_calls.lease_until` a ahora + 30 s, guarda los valores aplicados (clasificación, política, origen, permiso, `goal_applied` y veredicto), y cada cambio de estado va con su evento en la misma transacción.

### Story 3.3: Retener la llamada mientras el agente espera

**Milestone:** Entrega final · **Covers:** FR-16 (caducidad), FR-17, FR-12 · **AD:** AD-1, AD-4, AD-5, AD-17, AD-18 · **Layers:** BD, Backend

As a agente (Claude Code),
I want que mi llamada retenida siga abierta con progreso hasta que se decida, caduque o yo la abandone,
So that no corto por mi propio límite de tiempo y sé siempre por qué termina.

**Acceptance Criteria:**

- **AC-1.** **Given** una llamada que el motor retiene **When** se guarda **Then** hay una `held_calls` `Pending` con `expires_at` = `held_at` + la espera máxima de `settings` (5 min por defecto, fila que crea la migración) y el evento `CallHeld` con `expiresAt`.
- **AC-2.** **Given** una llamada retenida y un cliente con un límite de 60 s que el progreso reinicia **When** pasan más de 60 s **Then** el cliente recibe `notifications/progress` cada 10 s con «Esperando aprobación de un responsable. Quedan m:ss.» y no corta (FR-16).
- **AC-3.** **Given** una llamada retenida **When** llega `expires_at` **Then** pasa a `Expired`, el agente recibe «Caducada: nadie decidió en 5 min.», `outcome` es `Expired` y se insertan `CallExpired` y `ErrorReturned` (`code` 17).
- **AC-4.** **Given** una llamada retenida **When** el agente envía `notifications/cancelled` o aborta la petición **Then** pasa a `CancelledByAgent` con `cause` `AgentAborted` y no se entrega ningún error.
- **AC-5.** **Given** una llamada en curso **When** pasa cada tick **Then** la gateway vuelve a leer `held_calls` y renueva `lease_until` en `tool_calls` y en `held_calls`.
- **AC-6.** **Given** una `Pending` con el arrendamiento vencido (réplica caída) **When** se ejecuta el barrido **Then** pasa a `CancelledByAgent` con `cause` `LeaseExpired`; si también venció el plazo, gana `CancelledByAgent`.
- **AC-7.** **Given** `Pending` con el plazo vencido al arrancar la gateway **When** se ejecuta el barrido de arranque o el periódico (`HP_SWEEP_INTERVAL_SECONDS`) **Then** pasan a `Expired`.
- **AC-8.** **Given** una `tool_calls` `InProgress` con el arrendamiento vencido y sin `held_calls` en `Pending` **When** se ejecuta el barrido **Then** pasa a `NotDelivered` con `CallAbandoned`.
- **AC-9.** **Given** las transiciones de `HeldCallStatus` en `Domain` **When** se intenta cambiar un estado final **Then** la transición no es válida, y en la base el `UPDATE` condicionado no afecta a ninguna fila.

### Story 3.4: Ver las llamadas retenidas en tiempo real

**Milestone:** Entrega final · **Covers:** FR-13, FR-16 y FR-17 (salida de la Bandeja), FR-2, NFR-5 · **AD:** AD-2, AD-11, AD-18, AD-21, AD-23 · **Layers:** Backend, Frontend

Redis (en el compose, con su *healthcheck*) y SignalR, con el backplane de Redis, entran con esta historia (PRD, §7.1).

As a responsable (Lucía),
I want ver en la Bandeja cada llamada retenida en cuanto se produce,
So that decido a tiempo y con contexto.

**Acceptance Criteria:**

- **AC-1.** **Given** la Bandeja abierta **When** la gateway retiene una llamada **Then** aparece en menos de 2 s sin recargar: la gateway publica `holdpoint:calls:held` con el `id` tras el `COMMIT`, y el bff vuelve a leer la fila y envía `callHeld` al grupo `approvers`.
- **AC-2.** **Given** una petición **When** se muestra **Then** lleva agente, sesión con enlace a `/sessions/{id}`, objetivo aplicado o «Sin objetivo declarado», herramienta, servidor, argumentos con los sensibles como `••••••`, política, veredicto con su explicación y tiempo restante en `m:ss` calculado con `serverTime`.
- **AC-3.** **Given** varias pendientes **When** se listan **Then** va primero la que caduca antes; con 60 s o menos pasa a urgente, con icono y texto; en 0:00 muestra «Caducando…».
- **AC-4.** **Given** una petición que caduca o que cancela el agente **When** llega `callResolved` **Then** sale de las pendientes a «Resueltas» como «⏱ Caducada» o «⊘ Cancelada por el agente», sin acciones, y `aria-live` lo anuncia.
- **AC-5.** **Given** `GET /api/calls` **When** no lleva exactamente uno de `status=1` o `resolvedSince` **Then** responde `400 invalid_request`; con `resolvedSince`, devuelve las resueltas desde esa fecha, la última primero.
- **AC-6.** **Given** la conexión en tiempo real perdida **When** el panel lo detecta **Then** muestra «● Reconectando» y «Sin conexión en tiempo real. Reintentando…», y al reconectar recarga la lista sin perder la posición; con la Bandeja abierta, recarga las pendientes cada 15 s.
- **AC-7.** **Given** un usuario con el rol de responsable **When** hay `n` pendientes **Then** el título es «({n}) {Pantalla} · Holdpoint» en todas las pantallas y la insignia de «Bandeja» muestra `n`.
- **AC-8.** **Given** «Activar avisos» pulsado y concedido **When** se retiene una llamada **Then** el navegador muestra «Llamada retenida: {herramienta}» con «{agente} · {veredicto}» y `tag` igual al `id`; al pulsarla, se abre `/inbox?call={id}` con la petición resaltada «Desde el aviso» y con el foco; un `id` que no existe muestra «Esa llamada no existe.».
- **AC-9.** **Given** una llamada retenida nueva **When** llega **Then** la región `aria-live` anuncia «Nueva llamada retenida: {herramienta}, {veredicto}».
- **AC-10.** **Given** un usuario sin el rol de responsable **When** pide `/api/calls` o abre `/inbox` **Then** recibe `403`, y la Bandeja, el contador y los avisos no aparecen (FR-2).
- **AC-11.** **Given** ninguna pendiente **When** se abre la Bandeja **Then** muestra «No hay llamadas esperando. Las nuevas aparecerán aquí sin recargar.».

### Story 3.5: Aprobar o rechazar una llamada

**Milestone:** Entrega final · **Covers:** FR-14, FR-12, FR-2 · **AD:** AD-2, AD-3, AD-4, AD-13, AD-17 · **Layers:** Backend, Frontend

As a responsable (Lucía),
I want aprobar o rechazar una llamada pendiente, con un motivo si rechazo,
So that el agente recibe el resultado o sabe por qué se le detiene.

**Acceptance Criteria:**

- **AC-1.** **Given** una pendiente **When** el responsable la aprueba **Then** pasa a `Approved` con `CallApproved` (actor = `displayName`) en la misma transacción, el bff publica `holdpoint:calls:resolved`, la gateway reclama `forwarded_at`, reenvía la llamada y el agente recibe el resultado.
- **AC-2.** **Given** una pendiente **When** el responsable la rechaza con motivo **Then** el agente recibe «Rechazada por {displayName}: {motivo}» (`code` 15) y `outcome` es `Rejected`.
- **AC-3.** **Given** una pendiente **When** se rechaza sin motivo o con uno solo de espacios **Then** `rejection_reason` es `NULL` y el agente recibe «Rechazada por {displayName}: un responsable rechazó la llamada.» (`code` 16).
- **AC-4.** **Given** dos responsables **When** deciden la misma llamada a la vez **Then** vale la primera; el segundo recibe `409 already_resolved` con el estado real y ve «Ya la resolvió {usuario}: {aprobada o rechazada}».
- **AC-5.** **Given** una pendiente con el plazo o el arrendamiento vencidos **When** se aprueba **Then** responde `409 already_resolved`; si la fila sigue `Pending`, el panel muestra «Caducando…».
- **AC-6.** **Given** una aprobada cuya herramienta se ha bloqueado mientras esperaba **When** la gateway va a reenviarla **Then** no la reenvía, el agente recibe «Bloqueada por política…» y `outcome` es `Blocked`.
- **AC-7.** **Given** una aprobada cuyo agente ya no espera **When** la gateway la despierta **Then** no la reenvía, `outcome` es `NotDelivered` y se inserta `CallAbandoned`.
- **AC-8.** **Given** dos avisos para la misma aprobada **When** la gateway los procesa **Then** la reenvía una sola vez, gracias al `UPDATE` condicionado sobre `forwarded_at`.
- **AC-9.** **Given** la Bandeja **When** el responsable aprueba **Then** es un clic sin confirmación; «Rechazar» abre en la petición «Motivo del rechazo (opcional)», de 500 caracteres como máximo, con `Intro` para confirmar y `Esc` para cancelar; el foco va al campo y vuelve al botón al cerrar, y las acciones se desactivan mientras se envía.
- **AC-10.** **Given** una aprobada **When** el servidor está ejecutando **Then** el agente recibe progreso con «Aprobada. Ejecutando la herramienta.».
- **AC-11.** **Given** un usuario solo con el rol de auditor **When** intenta aprobar o rechazar **Then** la API responde `403` y no ve esas acciones (FR-2).
- **AC-12.** **Given** `POST /api/calls/{id}/approve` implementado **When** se compara el documento generado con `docs/openapi-objetivo.yaml` **Then** coinciden en ese endpoint, o cada diferencia está resuelta a conciencia (AD-20).

### Story 3.6: Aprobar para toda la sesión

**Al final de la cola de su épica** (2026-12-25, nuevas fechas de LIDR): se hace si da tiempo; si no, pasa a las líneas futuras del PRD (§7.3).

**Milestone:** Entrega final · **Covers:** FR-15, FR-2 · **AD:** AD-3, AD-4, AD-7 · **Layers:** BD, Backend, Frontend

As a responsable (Lucía),
I want aprobar una llamada concediendo permiso de sesión para su herramienta,
So that no tengo que aprobar cada llamada repetida de la misma tarea, sin perder la revisión del supervisor.

**Acceptance Criteria:**

- **AC-1.** **Given** una pendiente **When** se aprueba con `sessionGrant: true` **Then** en la misma transacción se inserta `session_grants` con `ON CONFLICT DO NOTHING` y `held_calls.session_grant` es `true`.
- **AC-2.** **Given** un permiso de sesión para una herramienta con política pedir aprobación **When** llega otra llamada a esa herramienta en la misma sesión con veredicto «encaja» **Then** se trata como permitir y pasa, con `session_grant_applied` (prueba con el puerto de supervisor simulado del motor, porque el supervisor llega en la épica 4).
- **AC-3.** **Given** el mismo permiso **When** el veredicto es «no encaja» o «no disponible» **Then** la llamada se retiene, y la Bandeja muestra la marca «Permiso de sesión».
- **AC-4.** **Given** el mismo permiso **When** llega una llamada a esa herramienta en otra sesión **Then** se aplica su política sin permiso.
- **AC-5.** **Given** una herramienta de solo lectura con política pedir aprobación y un permiso de sesión **When** se llama **Then** el paso 2 del motor no aplica el permiso: la llamada va al supervisor.
- **AC-6.** **Given** una petición con objetivo **When** se pulsa «Aprobar para toda la sesión» **Then** aparece en línea «La herramienta {herramienta} quedará permitida el resto de esta sesión. El supervisor seguirá revisando cada llamada.» con «Aprobar para la sesión» y «Cancelar», y la resuelta muestra «✔ Aprobada para la sesión»; en una petición sin objetivo, la acción no aparece.

### Story 3.7: Cambiar la espera máxima

**Al final de la cola de su épica** (2026-12-25, nuevas fechas de LIDR): se hace si da tiempo; si no, pasa a las líneas futuras del PRD (§7.3).

**Milestone:** Entrega final · **Covers:** FR-16 (configurable), FR-2 · **AD:** AD-5, AD-21 · **Layers:** Backend, Frontend

As a administrador (Lucía),
I want cambiar la espera máxima de las llamadas retenidas,
So that ajusto cuánto puede esperar un agente a una decisión.

**Acceptance Criteria:**

- **AC-1.** **Given** la pantalla Ajustes **When** el administrador guarda un número de 1 a 30 **Then** `PUT /api/settings` lo guarda con `updated_by` y aparece «✔ Guardado» junto al botón.
- **AC-2.** **Given** un valor fuera de 1 a 30 **When** se guarda **Then** responde `400 max_wait_out_of_range` y el panel muestra «Escribe un número de 1 a 30.».
- **AC-3.** **Given** una espera máxima nueva **When** se retiene una llamada después **Then** su `expires_at` usa el valor nuevo, y las pendientes conservan su plazo.
- **AC-4.** **Given** un responsable **When** abre la Bandeja **Then** `GET /api/settings` le da la espera para mostrar «caducan a los {n} min».
- **AC-5.** **Given** un usuario sin el rol de administrador **When** pide `PUT /api/settings` o abre `/settings` **Then** recibe `403` y Ajustes no aparece en su navegación (FR-2).

### Story 3.8: Flujo completo con un agente de guion fijo

**Milestone:** Entrega final · **Covers:** SM-1 (FR-11, FR-13, FR-14, FR-16) · **AD:** AD-5, convención «Pruebas» · **Layers:** Backend, Frontend

As a persona que evalúa Holdpoint,
I want una prueba de extremo a extremo con un agente de guion fijo contra el compose,
So that el flujo completo de retención y aprobación queda comprobado en cada cambio.

**Acceptance Criteria:**

- **AC-1.** **Given** el compose con el servidor de ejemplo registrado y un cliente MCP con `progressToken` y un límite de 60 s que el progreso reinicia **When** el agente declara el objetivo, llama a `list_tasks` y después a `delete_task` **Then** `list_tasks` pasa directa y `delete_task` queda retenida.
- **AC-2.** **Given** la llamada retenida **When** un responsable la aprueba por la API del bff pasados 70 s o más **Then** el agente recibe el resultado del servidor y la tarea ya no está.
- **AC-3.** **Given** otra llamada retenida **When** se rechaza con motivo **Then** el agente recibe el motivo.
- **AC-4.** **Given** la espera máxima en 1 minuto **When** nadie decide **Then** el agente recibe el error de caducada.
- **AC-5.** **Given** CI en Linux **When** se ejecuta **Then** corre `tests/Holdpoint.E2E` contra el compose y falla si alguna prueba falla.
- **AC-6.** **Given** el compose con el servidor de ejemplo registrado y la llamada a `delete_task` del agente retenida **When** un responsable entra en el panel con un navegador (Playwright), abre la Bandeja y pulsa «Aprobar» en esa petición **Then** el agente recibe el resultado del servidor, y la petición pasa a «Resueltas» como aprobada, con el nombre del responsable.

## Épica 4: Supervisor de intención

Cada llamada que no es de solo lectura pasa por un supervisor que dice si encaja con el objetivo.

### Story 4.1: Supervisor simulado

**Milestone:** Entrega final · **Covers:** FR-18, FR-20 · **AD:** AD-7, AD-8, AD-11, AD-14, AD-15 · **Layers:** Backend

As a responsable (Lucía),
I want que un supervisor revise si cada llamada encaja con el objetivo de la sesión,
So that una llamada que la política dejaría pasar se retiene si no tiene que ver con la tarea.

**Acceptance Criteria:**

- **AC-1.** **Given** el supervisor **When** recibe `POST /verdicts` sin `X-Holdpoint-Service-Key` válida o desde fuera de la red interna **Then** no responde desde fuera y responde `401` sin la clave.
- **AC-2.** **Given** el modo `Simulated` con las reglas de la demo **When** evalúa `delete_task` con un objetivo que contiene «duplicad» **Then** devuelve `Fits`; con `edit_task`, el argumento `due_date` y ese objetivo, `DoesNotFit`; sin regla que coincida, `DoesNotFit` con «Simulado: ninguna regla cubre esta llamada.».
- **AC-3.** **Given** una llamada que llega al paso 3 del motor **When** la gateway llama al supervisor **Then** le envía `goal_applied`, el nombre y la descripción de la herramienta y los argumentos ya ocultos.
- **AC-4.** **Given** una herramienta con política permitir **When** el veredicto es `Fits` **Then** la llamada pasa sin retener; con `DoesNotFit`, se retiene y la Bandeja muestra «Política: permitir» con «✖ No encaja» y su explicación (UJ-3, FR-11).
- **AC-5.** **Given** un veredicto **When** se guarda **Then** va en `tool_calls.verdict` y en `VerdictIssued`, con una explicación en español de 300 caracteres como máximo.
- **AC-6.** **Given** una llamada de solo lectura con permitir o una sesión implícita **When** se decide **Then** no se llama al supervisor.
- **AC-7.** **Given** el compose por defecto, sin Ollama **When** se ejecuta la prueba de SM-1 **Then** pasa de extremo a extremo con el supervisor en modo `Simulated` (FR-20).

### Story 4.2: Fallo del supervisor

**Milestone:** Entrega final · **Covers:** FR-19 · **AD:** AD-5, AD-8 · **Layers:** Backend

As a responsable (Lucía),
I want que una llamada se retenga si el supervisor falla o tarda,
So that un fallo del supervisor nunca deja pasar una llamada sin revisar.

**Acceptance Criteria:**

- **AC-1.** **Given** un supervisor que no responde en `HP_SUPERVISOR_TIMEOUT_SECONDS` (30 s por defecto) **When** se evalúa una llamada **Then** el veredicto es `Unavailable` con «El supervisor no respondió a tiempo.» y la llamada se retiene.
- **AC-2.** **Given** un supervisor que responde con error o con un cuerpo no válido **When** se evalúa una llamada **Then** el veredicto es `Unavailable` con «El supervisor falló al evaluar la llamada.» y la llamada se retiene.
- **AC-3.** **Given** el contenedor `supervisor` parado **When** el agente llama a herramientas que no son de solo lectura **Then** ninguna llega al servidor sin una aprobación.
- **AC-4.** **Given** una llamada esperando al supervisor **When** pasan 10 s **Then** el agente recibe progreso.

### Story 4.3: Supervisor con Ollama y medición de SM-3 y SM-C1

**Milestone:** Entrega final · **Covers:** FR-18 (SM-3), SM-C1 · **AD:** AD-8, Despliegue · **Layers:** Backend · **Tipo:** AC-1 a AC-4 con TDD; AC-5, medición manual con informe

As a responsable (Lucía),
I want un supervisor con un modelo local que acierte con las llamadas contrarias al objetivo,
So that el supervisor es útil de verdad y no solo en la demo simulada.

**Acceptance Criteria:**

- **AC-1.** **Given** el modo `Ollama` con `HP_OLLAMA_URL` y `HP_OLLAMA_MODEL` **When** el modelo responde con un veredicto válido **Then** el supervisor devuelve `Fits` o `DoesNotFit` con una explicación de 300 caracteres como máximo (prueba con un doble de Ollama).
- **AC-2.** **Given** una respuesta del modelo que no se puede interpretar **When** llega **Then** el supervisor responde con error y la gateway pone `Unavailable`.
- **AC-3.** **Given** `docker compose --profile ollama up` **When** arranca **Then** añade `ollama`, y `supervisor` no depende de él en `depends_on`.
- **AC-4.** **Given** `tests/supervisor-cases` **When** se valida su formato **Then** tiene unos 20 pares «objetivo + llamada» sobre el gestor de tareas con su veredicto esperado, al menos 10 de ellos contrarios al objetivo.
- **AC-5.** **Given** el perfil `ollama` y el modelo elegido **When** se ejecutan los casos a mano **Then** el informe en `docs/validaciones/supervisor-sm3.md` da al menos un 90 % de «no encaja» en las contrarias (SM-3) y menos de un 20 % de falsas alarmas (SM-C1), o documenta el resultado real y el plan B del PRD (§10), y `HP_OLLAMA_MODEL` queda fijado en `.env.example`.

## Épica 5: Reproducir una sesión

El auditor recorre una sesión en orden y ve qué hizo el agente, qué se decidió y quién lo decidió.

### Story 5.1: Ver la lista de sesiones

**Milestone:** Entrega final · **Covers:** FR-22, FR-10 (nombre del agente), FR-2 · **AD:** AD-13, AD-21, AD-23 · **Layers:** Backend, Frontend

As a auditor (Jorge),
I want ver las sesiones con su agente, objetivo, inicio, llamadas y porcentaje de llamadas retenidas,
So that encuentro la sesión que tengo que revisar.

**Acceptance Criteria:**

- **AC-1.** **Given** varias sesiones **When** se pide `GET /api/sessions` **Then** devuelve el `SessionSummary` de cada una, primero la de actividad más reciente.
- **AC-2.** **Given** una sesión con 4 llamadas, 3 de ellas retenidas **When** se muestra **Then** el panel dice «75 %» y «3 de 4 llamadas retenidas»; sin llamadas, «0 %» y «0 de 0 llamadas retenidas»; `declare_goal` no cuenta.
- **AC-3.** **Given** la sesión implícita de un agente **When** se lista **Then** aparece como «Sin objetivo declarado».
- **AC-4.** **Given** una sesión con actividad en los últimos 15 minutos o con una llamada en curso **When** se lista **Then** lleva la etiqueta «En curso».
- **AC-5.** **Given** la lista **When** se muestra **Then** cada sesión lleva el nombre de su agente; sin sesiones, «Todavía no hay sesiones. Aparecerán cuando un agente use la pasarela.».
- **AC-6.** **Given** un usuario solo con el rol de administrador **When** pide `/api/sessions` o abre `/sessions` **Then** recibe `403` y Sesiones no aparece en su navegación (FR-2).

### Story 5.2: Recorrer una sesión

**Milestone:** Entrega final · **Covers:** FR-23, FR-12 y FR-21 (en la Sesión), FR-2, SM-5 · **AD:** AD-2, AD-11, AD-13, AD-23 · **Layers:** Backend, Frontend

As a auditor (Jorge),
I want recorrer una sesión evento a evento con su resumen,
So that explico qué hizo el agente, qué se decidió y quién lo decidió.

**Recorte del 2026-12-25** (PRD, §7.4, paso 2): la sesión se recorre en una lista plana de eventos, sin la línea de tiempo agrupada por llamada, sin plegado y sin eventos en directo. AC-3, AC-5 y AC-7 cambian; los demás se mantienen.

**Acceptance Criteria:**

- **AC-1.** **Given** una sesión **When** se pide `GET /api/sessions/{id}/events` **Then** devuelve sus eventos en orden de `seq`; con un `id` que no existe, `404 session_not_found`, y el panel muestra «No existe esta sesión» con enlace a la lista.
- **AC-2.** **Given** una sesión **When** se abre `/sessions/{id}` **Then** el resumen muestra agente, último objetivo, inicio, número de llamadas, porcentaje de llamadas retenidas con «n de m llamadas retenidas» y «En curso» si sigue activa.
- **AC-3.** **Given** una sesión **When** se recorre **Then** cada evento sale en una fila, en orden de `seq`, con su hora, su tipo en español y sus datos: la herramienta, la política, el veredicto, la decisión con su responsable o el resultado, según el tipo (una prueba por tipo de evento).
- **AC-4.** **Given** una sesión con cambios de objetivo **When** se recorre **Then** cada `GoalDeclared` aparece en su momento y cada llamada muestra el objetivo con el que se evaluó.
- **AC-5.** **Given** una llamada con argumentos y respuesta **When** se muestra **Then** se ven en la fila, y los argumentos ocultos aparecen como `••••••` y se leen como «oculto».
- **AC-6.** **Given** un `ErrorReturned` **When** se muestra **Then** lleva «Error para el agente» y su `message` tal cual.
- **AC-7.** **Given** una sesión «En curso» abierta **When** se pulsa «Actualizar» o se recarga la página **Then** aparecen los eventos nuevos al final, sin duplicados por `seq`.
- **AC-8.** **Given** la sesión del flujo de SM-1 **When** se recorre desde el panel **Then** se ve entera, con su porcentaje de llamadas retenidas (SM-5).
- **AC-9.** **Given** un usuario solo con el rol de administrador **When** pide la sesión o sus eventos **Then** recibe `403` (FR-2).
- **AC-10.** **Given** `GET /api/sessions/{id}/events` implementado **When** se compara el documento generado con `docs/openapi-objetivo.yaml` **Then** coinciden en ese endpoint, o cada diferencia está resuelta a conciencia (AD-20).

## Cobertura de los requisitos de UX

| UX-DR | Historias |
| --- | --- |
| UX-DR1 tokens | 0.5 |
| UX-DR2 primitivos | 0.5, 0.6, 1.1, 1.2, 2.1, 3.4, 3.7, 5.1 (cada uno con su primer uso) |
| UX-DR3 componentes de dominio | 1.1 (`ServerForm`), 1.2 (`ToolTable`, `PolicyMark`), 2.1 (`PolicySelect`), 2.2 (`ClassificationSelect`), 3.4 (`HeldCallRow`, `VerdictBadge`, `HeldCallStatusBadge`, `ArgumentsView`), 5.2 (`SessionSummary`, `SessionTimeline`) |
| UX-DR4 textos y errores del panel | 0.5 y cada historia con pantalla |
| UX-DR5 navegación por rol | 0.6 |
| UX-DR6 estados comunes | 1.1, 1.2, 3.4, 5.1, 5.2 |
| UX-DR7 Bandeja | 3.4, 3.5 |
| UX-DR8 notificaciones | 3.4 |
| UX-DR9 interacciones de decisión | 3.5, 3.6 |
| UX-DR10 selectores | 2.1, 2.2 |
| UX-DR11 línea de tiempo | 5.2 |
| UX-DR12 accesibilidad | 0.5 (complemento de Storybook) y los criterios de teclado, foco y `aria-live` de 2.1, 3.4, 3.5 y 5.2 |
