- source_spec: `_bmad-output/implementation-artifacts/spec-0-3-arranque-en-un-paso-con-postgresql-y-migraciones.md`
  summary: Ninguna prueba ejecuta el contenedor `migrations` por el camino de error para comprobar que sale con código distinto de 0 y nombra la variable que falta.
  evidence: `MigratorMatrixTests` cubre el fallo en `Migrator.Run`, pero no `Program.cs` (su `catch` devuelve 1). Si `Program` pasara a devolver 0, nada lo detectaría. Hoy ningún servicio depende aún de `service_completed_successfully`; añadir un humo de esa fila de la matriz como muy tarde con la historia que introduzca `gateway` o `bff`.
- source_spec: none
  summary: Historia 0.5, objetivo 2 — contrato OpenAPI del bff: `docs/openapi.yaml` generado al compilar, el escrito a mano a `docs/openapi-objetivo.yaml`, prueba de contrato con `HP_UPDATE_OPENAPI=1` y comprobación en el hook `pre-commit` (AC-10).
  evidence: Francisco dividió la 0.5 en tres specs el 2026-12-14 (13 criterios en tres capas). Se hace en la misma rama `task/24-…` tras la spec del bff; la historia no se cierra sin ella.
- source_spec: none
  summary: Historia 0.5, objetivo 3 — panel: React con Vite, pantalla Entrar, `t()`, `tokens.css`, nginx en `:8081` con proxy al bff, Storybook y ESLint de capas (AC-2 y AC-3 en el panel, AC-6 a AC-9).
  evidence: Francisco dividió la 0.5 en tres specs el 2026-12-14. Depende del bff; se hace en la misma rama `task/24-…` tras el contrato OpenAPI; la historia no se cierra sin ella.
- source_spec: `_bmad-output/implementation-artifacts/spec-0-5-1-bff-acceso-al-panel.md`
  summary: Los contenedores propios (`bff`, `sample-server`, `migrations`) se ejecutan como root; ninguno de sus Dockerfile fija `USER $APP_UID`.
  evidence: Hallazgo 10 de la revisión de 0.5.1. Al cambiarlo, el volumen `logs` debe seguir siendo escribible por ese usuario.
- source_spec: `_bmad-output/implementation-artifacts/spec-0-5-1-bff-acceso-al-panel.md`
  summary: El servicio `bff` no tiene `healthcheck`; nginx (spec del panel, 0.5.3) solo podría esperarlo con `service_started`.
  evidence: Hallazgo 11 de la revisión de 0.5.1. Hoy ningún servicio depende de `bff`.
- source_spec: `_bmad-output/implementation-artifacts/spec-0-5-2-contrato-openapi-del-bff.md`
  summary: `MigratorTests.AC_2_la_primera_migracion_crea_los_roles_que_se_conectan_y_sin_contrasenas_en_db` falló una vez en la suite completa y pasó en cinco ejecuciones posteriores.
  evidence: Visto el 2026-12-20 al verificar la 0.5.2, sin conservar el mensaje. Probablemente un tiempo de espera al arrancar varios contenedores de Testcontainers a la vez; si se repite, guardar la salida y revisar la conexión de `hp_gateway` y `hp_bff` justo tras `Migrator.Run`.
- source_spec: `_bmad-output/implementation-artifacts/spec-0-6-1-bff-roles-por-endpoint.md`
  summary: Historia 0.6, objetivo 2 — panel: navegación por rol con «Salir», pantalla inicial del rol, «Sin permiso», páginas mínimas del menú, `h1` y título de la pestaña (AC-4 a AC-7). Borrador en `spec-0-6-2-panel-navegacion-por-rol.md`, con las decisiones de pantalla de Francisco.
  evidence: Francisco dividió la 0.6 en dos specs el 2026-12-20 (la spec entera medía unos 2.700 tokens). Se hace en la misma rama `task/28-…` tras la del bff; la historia no se cierra sin ella.
- source_spec: `_bmad-output/implementation-artifacts/spec-0-6-1-bff-roles-por-endpoint.md`
  summary: La prueba de AC-1 de la 0.6.1 solo recorre los endpoints de controllers del bff; el hub `PanelHub` de SignalR (épica 3) y cualquier `Map*` quedarían fuera de la comprobación de roles.
  evidence: Hallazgos de las capas blind y edge de la revisión de 0.6.1. `RoleHarness.IsBffController` filtra por `ControllerActionDescriptor`; AD-14 exige que «cada endpoint y el hub» declaren su rol. Al añadir el hub, ampliar la prueba.
- source_spec: `_bmad-output/implementation-artifacts/spec-0-7-configuracion-de-ejemplo-de-claude-code.md`
  summary: `deploy/claude-code/CLAUDE.md` puede cargarse en las sesiones de desarrollo de Holdpoint cuando trabajan con esa carpeta; valorar excluirlo en la configuración de Claude Code del repositorio (por ejemplo `claudeMdExcludes` en `.claude/settings.json`).
  evidence: Hallazgo de la capa blind en la revisión de 0.7. Francisco decidió mantener el nombre `CLAUDE.md` (AC-3); el arreglo toca el arnés, así que se aplaza.
- source_spec: `_bmad-output/implementation-artifacts/spec-revision-epica-0-panel-solo-en-localhost.md`
  summary: El humo `epic-0-AC2` solo detecta órdenes de cortafuegos en el paso 6 del README; no ve un texto que invite a cambiar el compose a todas las interfaces ni comprueba la viñeta de puertos de §2.4.
  evidence: Capas edge y verification-gap de la revisión. El compose real lo protege `epic-0-AC1`; es solo texto de documentación.
- source_spec: `_bmad-output/implementation-artifacts/spec-revision-epica-0-panel-solo-en-localhost.md`
  summary: El ticket de la gateway en el README (§6) y la épica dicen «publica solo `8080`», sin `127.0.0.1`; al implementarla, usar `127.0.0.1:8080:8080` (el humo `epic-0-AC1` fallará si no).
  evidence: Capa verification-gap. La spec prohíbe tocar las épicas.
- source_spec: revisión adversarial de `epic/14-base` (2026-12-20)
  summary: Si se cambia la contraseña de PostgreSQL del bff en el fichero de entorno después del primer arranque, el login responde 500, porque el rol `hp_bff` ya existe con la contraseña anterior.
  evidence: Hallazgo menor de `/revision-adversarial`. Arreglo posible: que las migraciones actualicen la contraseña del rol en cada arranque, o documentar que hay que borrar el volumen.
- source_spec: revisión adversarial de `epic/14-base` (2026-12-20)
  summary: nginx del panel resuelve `bff` una sola vez al arrancar; si se recrea el contenedor del bff con otra IP, el panel responde 502 hasta reiniciar nginx.
  evidence: Hallazgo menor de `/revision-adversarial`. Arreglo posible: `resolver 127.0.0.11` con `proxy_pass` a una variable, o `depends_on` con `restart: true`.
- source_spec: revisión adversarial de `epic/14-base` (2026-12-20)
  summary: Las claves de Data Protection del bff (cookie `hp_session`) se guardan sin cifrar en su volumen.
  evidence: Hallazgo menor de `/revision-adversarial`, ya anotado como pendiente al empezar la 0.6. Decidir si se cifran (certificado o DPAPI) o se llevan a las líneas futuras del PRD junto al despliegue en red.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-2-ver-las-herramientas-de-un-servidor.md`
  summary: El enlace «Ir a {pantalla}» de «Sin permiso» sale con el azul por defecto del navegador, casi ilegible en modo oscuro.
  evidence: Hallazgo 1 de la revisión de la 1.2, que lo corrigió solo en la pantalla Servidor. `Forbidden.tsx` pinta un `<Link>` sin clase y ningún CSS del panel da estilo a `a`. Arreglo - una clase con `color: var(--acento)`.
- source_spec: `_bmad-output/implementation-artifacts/spec-1-2-ver-las-herramientas-de-un-servidor.md`
  summary: Historia 1.3 - el bff lee el servidor y sus herramientas en dos consultas con conexiones distintas; con la relectura, un `GET /api/servers/{id}` podría devolver el `toolsReadAt` anterior con las herramientas nuevas.
  evidence: Hallazgo 8 de la revisión de la 1.2. `ServersController.ReadAsync` llama a `FindAsync` y a `ListToolsAsync`. Hoy no puede pasar, porque nada actualiza `servers` ni `tools`; la 1.3 introduce ese `UPDATE`. Arreglo posible - leer las dos en una transacción `REPEATABLE READ` o en una sola consulta.
