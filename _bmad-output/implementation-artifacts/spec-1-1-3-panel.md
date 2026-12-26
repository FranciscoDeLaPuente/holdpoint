---
title: 'Historia 1.1 (3 de 3): Servidores y Alta de servidor en el panel'
type: 'feature'
created: '2026-12-26'
status: 'in-progress'
baseline_commit: '7081ee953b48fdd7a43b5aadfbd0a5509210cc1c'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-1-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/DESIGN.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El bff ya registra y lista servidores (`POST` y `GET /api/servers`), pero en el panel `/servers` es solo un `h1`: el administrador no puede registrar un servidor ni ver los que hay (FR-3).

**Approach:** La lista en `/servers` y el alta en `/servers/new`, con el componente `ServerForm`, los primitivos `EmptyState`, `ErrorState`, `Skeleton` y `ConfirmDialog`, y los textos de cada error por `ErrorCode` y `ConnectionFailureReason`. Tercera y última spec de la historia 1.1 (Issue #3, ticket #6).

## Boundaries & Constraints

**Always:**
- Capas de AD-23: las páginas piden los datos y navegan; `components/` recibe props y *callbacks*; `ui/` no conoce textos ni dominio.
- Textos con `t()` y clave en `es.json`; los de errores y motivos, literales de EXPERIENCE.md. CSS solo con tokens semánticos.
- TSDoc en español en todo lo exportado; código en inglés.
- La credencial va en un campo de contraseña, se vacía con cualquier fallo del alta y no se guarda en la caché de consultas, la URL ni el almacenamiento del navegador.
- Un `401` con `code` 13 sigue llevando a `/login`.

**Never:**
- Ni el contenido de la pantalla Servidor, ni la relectura (1.2 y 1.3).
- Ni cambios en el bff, la gateway o `domain/enums.ts`, ni dependencias nuevas.
- Ni cambios en las pruebas existentes (`test/setup.ts` sí se amplía).

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Otros errores del alta | `code` 3 con `reason` 6, 5, 19 | El texto de su `code` en EXPERIENCE.md, en un `role="alert"` | Conserva nombre y URL, vacía la credencial |
| Fallo sin `code` | 500, 502 o red caída | «No se pudo completar. Inténtalo de nuevo.» | Igual |
| `code` 2 o 3 sin `reason` conocido | — | `{motivo}` es «error inesperado» | Igual |
| Solo espacios | Un campo con espacios | «Registrar» desactivado | — |
| Interrumpir el alta | Mientras conecta, «Cancelar», un enlace de la navegación o «Atrás»; en el diálogo, «Interrumpir y salir» | Corta la petición (`AbortSignal`), va a la pantalla elegida y se queda en ella, sin saltar a `/servers/{id}` | — |
| Seguir esperando | En el diálogo, «Seguir esperando» o `Esc` | Se cierra, sigue en el alta y la petición no se corta | — |
| Respuesta con el diálogo abierto | Llega un 201, o un error | Se cierra solo: el 201 lleva a `/servers/{id}`; el error se ve en el formulario | Igual que sin diálogo |
| Ir a `/login` mientras conecta | «Salir», o un `401` con `code` 13 | Va a `/login` sin diálogo y corta la petición | — |
| Lista cargando | `GET /api/servers` pendiente | Filas esqueleto con `role="status"` y nombre «Cargando» | — |
| Error al cargar | 500, red caída, o un 200 que no es una lista | «No se pudo completar. Inténtalo de nuevo.» y «Reintentar», que vuelve a pedirla | La navegación sigue disponible |
| Falla un refresco con la lista ya cargada | — | Se conserva la lista | — |

**Decisiones (Francisco, 2026-12-26):**
- `/servers/{id}` es, hasta la 1.2, una página mínima con el `h1` «Servidor», y el nombre de cada servidor de la lista enlaza a ella.
- Se puede escribir por encima de la longitud: «Registrar» se desactiva y el campo muestra «Máximo {n} caracteres.».
- Salir del alta mientras conecta abre antes un diálogo que avisa de que se interrumpirá el intento de conexión.
- Storybook: en esta spec, una historia por estado de cada componente.
- La spec se mantiene entera, aunque pasa de 1.600 tokens.

</frozen-after-approval>

## Code Map

Todo en `src/panel/src/`:

- `api/client.ts` -- `request` y `ApiError`: añadir `reason?: number` leído del `ProblemDetails`, y `api.servers()` y `api.registerServer(body, signal)`. `servers()` lanza un error si el 200 no es una lista: varias pruebas existentes responden `me` a toda petición y abren `/servers`.
- `api/queryClient.ts` -- no cambia: reintenta 2 veces (1 s y 2 s) solo lo que no es `ApiError`.
- `routes.tsx` -- `/servers/*` pasa a `/servers`, `/servers/new` y `/servers/:id`, con `guarded(screens.servers, …)`; `Forbidden` ya cubre AC-13.
- `i18n/errors.ts` -- `errorText(code, reason?)`. Las claves van literales en un `switch` o un mapa: `i18n.test.tsx` busca `t('…')` en el código y falla con claves compuestas.
- `i18n/i18n.test.tsx` -- simula `i18n/index` solo con `t`: el formato de fecha va en otro fichero (`i18n/format.ts`).
- `ui/TextField/`, `ui/Button/` -- añadir `error?: string` (texto bajo el campo, con `aria-describedby` y `aria-invalid`) y `variant` `secondary` y `danger` (DESIGN.md → `boton-secundario`, `boton-peligro`), sin cambiar lo que hay.
- `pages/Login/` -- patrón de formulario con `useMutation` y foco tras el error; `Login.module.css` `.error`, estilo del aviso para `ErrorState`.
- `navigation/usePageTitle.ts`, `test/renderApp.tsx` (`stubFetch`, `json`, `problem`) -- se reutilizan. `problem` no admite `reason`: las pruebas componen esa respuesta.
- `mockups/key-servers.html` (junto a EXPERIENCE.md) -- composición de las dos pantallas, el aviso de error y el estado vacío.
- `test/setup.ts` -- jsdom no implementa `showModal` ni `close` de `<dialog>`: las pruebas los sustituyen aquí (ponen y quitan `open`; `close` emite `close`).
- `catalog.navigation.test.tsx` -- modelo para el catálogo de las historias nuevas, en su propio fichero.
- `styles/tokens.css`, `styles/tokens.test.ts`, `eslint.config.js` -- tokens, literales prohibidos y regla de capas.

## Tasks & Acceptance

**Execution:**
- [ ] `src/panel/src/api/client.ts` -- `reason`, tipos `ServerSummary` y `RegisterServerRequest`, y las dos llamadas.
- [ ] `src/panel/src/i18n/es.json`, `errors.ts`, `format.ts` -- textos de pantallas, errores y motivos; fecha como «27 nov 2026, 10:42», en la zona horaria del navegador.
- [ ] `src/panel/src/ui/{EmptyState,ErrorState,Skeleton,ConfirmDialog}/`, `ui/TextField/`, `ui/Button/` -- primitivos nuevos y variantes; `ErrorState` sirve también de aviso del formulario, sin botón; `ConfirmDialog`, sobre `<dialog>` nativo con `showModal`.
- [ ] `src/panel/src/components/{ServerForm,ServerTable}/` -- formulario de alta y tabla de servidores.
- [ ] `src/panel/src/pages/{Servers,ServerNew,Server}/`, `routes.tsx` -- páginas y rutas.
- [ ] `src/panel/src/**/*.test.tsx` -- una prueba por criterio, las filas de la matriz, una por primitivo nuevo y el catálogo de historias.

**Acceptance Criteria:** conservan el número de la historia 1.1 y cubren solo la parte del panel, con el fetch simulado.
- AC-1. Given `/servers/new` con los tres campos rellenos, when se pulsa «Registrar» y la API responde `201` con `id`, then se envió `POST /api/servers` con `{ name, url, credential }` y el panel navega a `/servers/{id}`.
- AC-2. Given un `422` con `code` 2 y cada `reason` de 1 a 8, when se registra, then un `role="alert"` muestra «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.» con el motivo de EXPERIENCE.md, el nombre y la URL se conservan y la credencial queda vacía.
- AC-3. Given un `422` con `code` 22, when se registra, then muestra «El servidor no aceptó la credencial. No se ha guardado nada.».
- AC-6. Given un `409` con `code` 4, when se registra, then «Ya hay un servidor con ese nombre.» es la descripción accesible del campo Nombre, que queda inválido, y no hay aviso general.
- AC-9. Given un `503` con `code` 20, when se registra, then muestra «No se pudo llegar a la pasarela. No se ha guardado nada.».
- AC-10. Given el formulario, when falta un campo o uno supera su longitud (101, 2049 o 4097), then «Registrar» está desactivado; con los tres y como mucho 100, 2048 y 4096, activo; mientras espera, el botón dice «Conectando…» y está desactivado; un campo que se pasa muestra «Máximo {n} caracteres.» como su descripción accesible; y, sin nada en curso, «Cancelar» vuelve a `/servers` sin haber enviado nada.
- AC-11. Given la API con dos servidores, when un Admin abre `/servers`, then una tabla muestra de cada uno el nombre (enlace a `/servers/{id}`), la URL, el número de herramientas y «Última lectura» con su fecha, y ninguna columna de credencial; con `[]`, «Todavía no hay servidores. Registra el primero.»; y en ambos casos «Registrar servidor» lleva a `/servers/new`.
- AC-13. Given un Approver o un Auditor, when abre `/servers` o `/servers/new`, then ve «No tienes permiso para ver esta pantalla.», su navegación no tiene Servidores y no se llama a `/api/servers`. (Ya se cumple desde la 0.6: su prueba nace en verde y queda como regresión.)
- AC-23 (nuevo, solo de esta spec). Given un alta esperando respuesta, when se pulsa «Cancelar», then no cambia de pantalla y se abre un diálogo modal con el título «¿Salir del alta?», el texto «Se interrumpirá el intento de conexión con el servidor.» y los botones «Seguir esperando», con el foco, e «Interrumpir y salir».
- AC-24 (nuevo, solo de esta spec). Given las historias de Storybook, when se pintan, then existen, en claro y oscuro, las de «Historias» (Design Notes).

## Implementation Notes

## Spec Change Log

## Review Triage Log

## Design Notes

- `h1` y título de la pestaña: «Servidores», «Alta de servidor» y «Servidor». Etiquetas: «Nombre», «URL» y «Credencial». Columnas: «Nombre», «URL», «Herramientas» y «Última lectura». «Registrar servidor», «Registrar», «Cancelar» y «Reintentar» son botones.
- Tras un fallo, el foco va al Nombre si el error es el 4; si no, a la Credencial. El aviso se mantiene hasta el siguiente envío, como en Entrar.
- Historias: `ServerForm` `Empty`, `Filled`, `Connecting`, `ConnectionError`, `NameTaken`, `TooLong`; `ServerTable` `Default`; `EmptyState` `Default`; `ErrorState` `Default`, `WithRetry`; `Skeleton` `Default`; `ConfirmDialog` `Open`; `Button` `Secondary`, `Danger`; `TextField` `WithErrorText`. Viven junto a su componente.
- El diálogo sale de `useBlocker` de React Router, que no bloquea el destino `/login` ni la navegación tras el 201. No cubre cerrar la pestaña ni recargar.
- Tras el alta se navega con `replace`: «Atrás» no vuelve al formulario. Cortar la petición cancela el alta en la gateway, porque el bff le pasa su cancelación.

## Verification

**Commands:**
- `cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook` -- todo sin errores.
- `bash tests/smoke/1-1-AC1b_alta_por_el_bff.sh && bash tests/smoke/0-5-AC6_panel_en_8081.sh` -- `OK` en cada uno.

**Manual checks:**
- Con el compose, en un navegador: registrar `sample-server`, ver la lista, repetir el nombre y probar una URL que no responde, en claro y oscuro.
