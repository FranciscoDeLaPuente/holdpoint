# Epic 0 Context: Base

<!-- Compiled from planning artifacts. Edit freely. Regenerate with compile-epic-context if planning docs change. -->

## Goal

Dejar la base sobre la que se construye todo Holdpoint, sin funcionalidad de negocio. Primero se comprueba con Claude Code real que se cumplen los dos supuestos de los que dependen la sesión y la espera de la pasarela: que el modelo pasa el identificador de sesión en cada llamada y que el progreso MCP evita su límite de 60 s. Si no se cumplen, se aplica la contingencia antes de construir la pasarela. Después llega el esqueleto conectado: la solución .NET con `Holdpoint.Domain`, la CI en Linux y Windows, el arranque en un paso con PostgreSQL y migraciones, el servidor de ejemplo aislado tras la red de la pasarela, el acceso al panel con roles y los ficheros de ejemplo para conectar Claude Code. Quien evalúa arranca el sistema con un comando y entra con su rol.

## Stories

- Story 0.1: Validar los supuestos de AD-5 y AD-6 con Claude Code
- Story 0.2: Solución, Holdpoint.Domain e integración continua
- Story 0.3: Arranque en un paso con PostgreSQL y migraciones
- Story 0.4: Servidor de ejemplo detrás de la pasarela
- Story 0.5: Entrar en el panel
- Story 0.6: Navegar según mis roles
- Story 0.7: Configuración de ejemplo de Claude Code

## Requirements & Constraints

- **Validación (0.1).** Es una comprobación manual con informe, fuera del ciclo TDD. Se hace con un servidor MCP de prueba sin estado (revisión 2026-07-28), derivado de `poc/pasarela`. El informe en `docs/validaciones/validacion-ad5-ad6.md` concluye, para cada supuesto, «se mantiene» o «se aplica la contingencia». Una contingencia se lleva a Francisco antes de la épica 3, y en esta historia no se toca la arquitectura. Hay que medir:
  - cuántas llamadas, en una tarea de 10 o más, llevan el `holdpoint_session` que devolvió `declare_goal` (el supuesto se cumple si lo llevan todas);
  - si Claude Code envía `progressToken` y si una herramienta de 5 minutos, con progreso cada 10 s y sin tocar `MCP_TOOL_TIMEOUT`, llega a su resultado pasados los 60 s;
  - qué llega a la pasarela cuando la persona cancela: `notifications/cancelled`, la petición abortada o nada;
  - qué pasa al pasar a segundo plano después de 120 s, y si la llamada sigue abierta.
- **Lo que ya se sabe por la prueba de concepto.** Con Claude Code 2.1.331 y el SDK 2.4.0, el `progressToken` llegaba en `_meta` y el progreso reiniciaba el límite de 60 s. La cancelación se propagaba. Claude Code declara Tasks de MCP, pero sin probar. El `HttpClient` del transporte de cliente corta a los 100 s si no se le da un `Timeout` infinito. Falta comprobar el paso de `holdpoint_session`, la cancelación con la revisión 2026-07-28 y el paso a segundo plano.
- **Acceso.** Se entra con usuario y contraseña de prueba. Con credenciales incorrectas no se entra, y sin sesión la API rechaza todo salvo el login. Los roles son administrador, responsable y auditor, y se suman cuando un usuario tiene varios. Todo endpoint, salvo el login, declara su rol; sin él, la respuesta es `403 forbidden`.
- **Aislamiento.** El servidor de ejemplo solo es accesible desde la red de la pasarela: una llamada directa falla (SM-2).
- **Secretos.** En el repositorio solo está `.env.example`, con valores que empiezan por `prueba-`. gitleaks se ejecuta en el hook de commit y, en CI, sobre todo el historial.
- **Arranque.** `cp .env.example .env` y `docker compose up` desde la raíz, sin cuentas externas (SM-4). Debe funcionar en Linux y en Windows con Docker Desktop.
- **Idioma.** El panel y los mensajes al agente van en español, con los textos fuera del código: `t()` en el panel y JSON en `Domain`.
- **Pruebas.** TDD obligatorio. Las pruebas de cada criterio las escribe antes del código un subagente aislado. En las historias de infraestructura, cada criterio es un script de bash en `tests/smoke/`.

## Technical Decisions

- **Sesión (AD-6).** La gateway sirve MCP sin estado (`HttpServerSessionMode.Stateless`, revisión 2026-07-28, sin `Mcp-Session-Id`). `declare_goal` crea la sesión y devuelve su identificador. La gateway añade `holdpoint_session` al esquema de cada herramienta y lo retira antes de reenviar la llamada al servidor. `SessionResolver` traduce agente + identificador a `sessions.id`; si el identificador falta, no se conoce o es de otro agente, la llamada va a la sesión implícita y se retiene. **Contingencia:** modo con estado con vuelta a `initialize` (`-32022`) o el híbrido `StatefulForInitializeClients`; solo cambia `SessionResolver`.
- **Espera (AD-5).** Camino A: la respuesta de `tools/call` se mantiene abierta, con `notifications/progress` cada 10 s y un mensaje en español con el tiempo que queda. Si el agente abandona (petición abortada o `notifications/cancelled`), la llamada pasa a `CancelledByAgent`. **Contingencia:** documentar `MCP_TOOL_TIMEOUT` y dejar el camino B (Tasks de MCP) como alternativa.
- **`Holdpoint.Domain` (AD-9).** Es la única definición de los enumerados, con el valor explícito de cada número, que empieza en 1 y nunca se reutiliza. También contiene la clasificación, la política propuesta, las transiciones, la ocultación y los errores al agente. No depende de nada de infraestructura. `src/panel/src/domain/enums.ts` se genera desde él, y una prueba lo comprueba (con `HP_UPDATE_ENUMS=1` lo reescribe).
- **Esquema (AD-3, AD-12, AD-22).** Las migraciones SQL de `db/migrations/` las aplica `Holdpoint.Data.Migrations` con DbUp (`schema_versions`). Crean los roles `hp_gateway` y `hp_bff` con las contraseñas que llegan como variables, y sus `GRANT` por escritor único. El SQL vive solo en `db/queries/{gateway,bff}/`, un fichero por consulta, con Dapper y sin literales en el código. PostgreSQL 18 usa UTF8 e ICU `und`. Los identificadores son UUID v7 y las claves foráneas se llaman `<tabla>_id`.
- **Despliegue (AD-15).** Solo se publican `gateway:8080` (`/mcp`) y `panel:8081`. La red `servers` la comparten únicamente gateway y sample-server, y `/internal` solo responde en `:8090`. No se montan carpetas del proyecto. Hay volúmenes `pgdata` y `logs`. `migrations` espera a que `postgres` esté sano, y `bff` y `gateway` esperan a que `migrations` termine con éxito. Redis llega con la épica 3.
- **Autenticación (AD-14).** El panel usa una cookie `HttpOnly` con `SameSite=Strict` y los roles como claims; las claves de Data Protection se guardan en PostgreSQL. Los agentes usan `Bearer` y los servicios, `X-Holdpoint-Service-Key`. Los usuarios (`HP_USERS__n__*`) y los agentes (`HP_AGENTS__n__*`) se definen en `.env`. En memoria solo quedan los hashes, sin tablas de usuarios.
- **bff y panel.** El bff va en capas (AD-21) y genera `docs/openapi.yaml` al compilar (AD-20), con prueba de contrato y hook. El panel va en tres capas (`ui/`, `components/`, `pages/`), con `tokens.css`, Storybook con el complemento de accesibilidad y ESLint de capas (AD-23). nginx hace de proxy de `/api` y `/hubs`. Los logs son JSON de Serilog, con retención de 30 días.
- **Servidor de ejemplo.** Cinco herramientas con anotaciones fijas: `list_tasks` es ReadOnly, `create_task` es Normal, `edit_task` no lleva anotaciones, y `archive_task` y `delete_task` son Destructive. Unas 10 tareas en memoria, con duplicados. Exige `Bearer` con `HP_SAMPLE_SERVER_TOKEN`.
- **Claude Code.** `deploy/claude-code/` tiene un `.mcp.json` con `Bearer ${HP_AGENT_TOKEN}`, sin token escrito, un `managed-settings.json` que solo permite el servidor de Holdpoint y un `CLAUDE.md` con la instrucción de declarar el objetivo y pasar el identificador en cada llamada.
- **Stack.** .NET SDK 10.0.404, ModelContextProtocol.AspNetCore 2.4.0, xUnit v3 sobre Microsoft Testing Platform, React 19 con Vite 8 y gitleaks 8.30.1.

## UX & Interaction Patterns

- Pantalla Entrar (`/login`). Con un error, muestra «Usuario o contraseña incorrectos.», vacía la contraseña, conserva el usuario y no dice cuál de los dos falla. Un `401` en cualquier pantalla lleva a `/login` y, al entrar, vuelve a la ruta pedida.
- Navegación lateral con las pantallas de los roles del usuario, su `displayName`, sus roles («Administración · Responsable · Auditoría») y «Salir». Lo que un rol no puede usar no se muestra.
- Pantalla inicial: el responsable va a la Bandeja, el administrador a Servidores y el auditor a Sesiones. Con varios roles manda ese orden. En una ruta de otro rol aparece «No tienes permiso para ver esta pantalla.».
- Cada pantalla tiene un único `h1`, y el título de la pestaña es «{Pantalla} · Holdpoint». El panel cumple WCAG 2.2 AA, tiene modo claro y oscuro con `prefers-color-scheme`, y no usa valores literales fuera de `tokens.css`.

## Cross-Story Dependencies

- **0.1 va primero.** Es requisito para la épica 3 (gateway, sesión y espera). Su resultado puede cambiar `SessionResolver` o el mecanismo de espera, pero no bloquea 0.2-0.7.
- 0.2 es la base del resto: solución, `Domain`, enumerados y CI.
- 0.3 depende de 0.2. A partir de ella, 0.4 añade `sample-server` al compose y 0.5 añade `bff`, `panel` y la tabla `data_protection_keys`.
- 0.6 depende de 0.5. Sus criterios de rol se aplican luego en todas las épicas.
- 0.7 se apoya en la instrucción validada en 0.1 y en el compose de 0.3 y 0.4. Su hito es «Entrega final»; el resto de la épica es de la entrega 2.
- La épica 1 necesita 0.4 (servidor que registrar) y 0.5-0.6 (panel con roles).
