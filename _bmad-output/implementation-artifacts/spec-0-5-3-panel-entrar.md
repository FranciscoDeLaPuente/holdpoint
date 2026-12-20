---
title: 'Historia 0.5 (3 de 3): panel con la pantalla Entrar'
type: 'feature'
created: '2026-12-20'
status: 'done'
baseline_commit: 'faf4a28cd36d90afead7925236bfdd7417b850b5'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/DESIGN.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md'
  - '{project-root}/docs/openapi.yaml'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** El bff ya deja entrar, pero no hay panel: nadie puede usar los usuarios de prueba desde el navegador, y faltan la base que usarán todas las pantallas (textos con `t()`, `tokens.css`, primitivos con Storybook, regla de capas) y nginx en `:8081` (FR-1, NFR-5, AD-15, AD-23).

**Approach:** `src/panel` con React y Vite en las tres capas de AD-23: la pantalla Entrar (`pages/Login`) con los primitivos `Button` y `TextField`, el fichero de textos con `t()`, `tokens.css` con las tres capas de DESIGN.md, Storybook con el complemento de accesibilidad, ESLint con la regla de capas, y el servicio `panel` (nginx) en el compose, con *fallback* a `index.html` y proxy de `/api` y `/hubs` al bff. Tercera de las tres specs de la historia 0.5 (Issue #24); cierra la historia.

## Boundaries & Constraints

**Always:** Versiones del Stack: Node 24, TypeScript 7.0.2, React 19.3.1, Vite 8.4.0, `@vitejs/plugin-react` 6.3.0, `react-router` 8.5.3, `@tanstack/react-query` 5.108.4, Vitest 5.1.2, jsdom 31.0.1, `@testing-library/react` 16.3.3, `@testing-library/user-event` 14.6.13, Storybook 10.6.9 (`@storybook/react-vite`, `@storybook/addon-a11y`), ESLint 10.16.0, nginx 1.30.8-alpine; `package-lock.json` en el repositorio. Sin librería de componentes; CSS Modules. Un componente, una carpeta (`X.tsx`, `X.module.css`, `X.stories.tsx`, `X.test.tsx`). Textos de EXPERIENCE.md tal cual, por clave, con `t()`. Los primitivos de `ui/` no conocen textos ni tipos de Holdpoint: reciben etiquetas por props. `enums.ts` no se edita a mano. Accesibilidad de EXPERIENCE.md: etiquetas asociadas, foco visible, un `h1`, todo con teclado. Código en inglés y comentarios en español.

**Never:** Ni `AppShell`, navegación, «Salir», pantalla inicial por rol ni `403` (llegan con 0.6). Ni SignalR ni hub (solo el proxy de `/hubs` en nginx). Ni tipos generados desde el OpenAPI. Ningún cambio en el bff. Ningún puerto publicado salvo `panel:8081`.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Entrar sin ruta pedida | Credenciales correctas en `/login` | Va a `/` | — |
| Entrar tras un `401` | Se pidió `/x` sin sesión | Lleva a `/login` y, al entrar, vuelve a `/x` | — |
| Credenciales incorrectas | `401` con `code` 1 | «Usuario o contraseña incorrectos.»; contraseña vacía, usuario conservado | Sin decir cuál falla |
| Campo vacío | Usuario o contraseña sin escribir | No se envía; el campo vacío recibe el foco | — |
| Esperando respuesta | Login enviado | «Entrar» desactivado hasta la respuesta | — |
| Fallo sin `code` | `500`, `502` o red caída | «No se pudo completar. Inténtalo de nuevo.» | Usuario y contraseña se conservan |
| Ruta del panel en nginx | `GET /login` o `/inbox` | `index.html` | — |
| `/api` y `/hubs` en nginx | `GET /api/auth/me` sin cookie | La respuesta del bff (`401` con `code` 13), no `index.html` | — |

**Decisiones (Francisco):**
- 2026-12-14: la historia 0.5 se divide en tres specs (bff, contrato OpenAPI y panel), en la misma rama; esta es la tercera.
- 2026-12-20: tras entrar, una página provisional en `/` (y en cualquier ruta del panel aún sin pantalla) con el `h1` «Holdpoint» y «Has entrado como {displayName}.», sin «Salir»; 0.6 la sustituye por la pantalla inicial del rol.
- 2026-12-20: la spec se mantiene entera aunque pasa de 1600 tokens.

</frozen-after-approval>

## Code Map

- `src/panel/src/domain/enums.ts` -- ya existe (generado por `DomainEnumsTests`, `HP_UPDATE_ENUMS=1`); el panel lo usa para `Role` y `ErrorCode`. No se toca.
- `src/panel/` -- proyecto nuevo: `package.json` (scripts `dev`, `build`, `test`, `lint`, `build-storybook`), `vite.config.ts` con proxy de `/api` al bff en desarrollo, `tsconfig.json`, `eslint.config.js`, `.storybook/`, `index.html`, `src/main.tsx` y el router.
- `src/panel/src/ui/Button/`, `ui/TextField/` -- primitivos (DESIGN.md → Components: `boton-principal`, `campo-texto`; estados normal, foco, desactivado y error).
- `src/panel/src/pages/Login/` -- la pantalla (maqueta `mockups/key-login.html`): «Holdpoint», «Usuario», «Contraseña», «Entrar» y el error; el título de la pestaña es «Entrar · Holdpoint».
- `src/panel/src/i18n/` -- fichero de textos (`es.json`) y `t()`; una clave por texto. Los errores salen por `ErrorCode` (EXPERIENCE.md → Voice and Tone).
- `src/panel/src/api/` -- cliente `fetch` del bff (mismo origen, `credentials: 'same-origin'`). Un `401` con `code` 13 lleva a `/login` con la ruta pedida.
- `src/panel/src/styles/tokens.css` -- tres capas de DESIGN.md → Colors, Typography, Layout & Spacing y Shapes.
- `src/panel/Dockerfile`, `src/panel/nginx.conf` -- build con `node:24` y `nginx:1.30.8-alpine`; `try_files` a `index.html`, `location /api` y `/hubs` (con `Upgrade`) a `http://bff:8080`.
- `docker-compose.yml` -- servicio `panel`: publica `8081:8081`, red `internal`, `depends_on: bff`. `tests/smoke/0-3-AC6_sin_puertos_ni_montajes.sh` ya admite `panel:8081`.
- `.github/workflows/ci.yml` -- job nuevo `panel` (Linux, Node 24): `npm ci`, `lint`, `test`, `build` y `build-storybook`.
- `docs/openapi.yaml` -- forma de `login`, `me` y de `ProblemDetails`.

## Tasks & Acceptance

**Execution:**
- [x] `src/panel/` -- proyecto, configuración, ESLint, Storybook y router.
- [x] `src/panel/src/i18n/`, `styles/tokens.css`, `api/` -- base compartida.
- [x] `src/panel/src/ui/Button/`, `ui/TextField/`, `pages/Login/` -- con sus historias y pruebas.
- [x] `src/panel/src/pages/Home/` -- la página provisional tras entrar (pide `GET /api/auth/me` para el `displayName`).
- [x] `src/panel/src/**/*.test.ts(x)` -- pruebas de AC-2, AC-3, AC-7, AC-8 y AC-9 y de la matriz.
- [x] `src/panel/Dockerfile`, `nginx.conf`, `docker-compose.yml` y `tests/smoke/0-5-AC6_panel_en_8081.sh` -- servicio `panel` y su humo.
- [x] `.github/workflows/ci.yml` -- job `panel`.

**Acceptance Criteria:**
- AC-2. Given la pantalla Entrar, when la API responde `401` con `code` 1, then muestra «Usuario o contraseña incorrectos.», vacía la contraseña, conserva el usuario y no dice cuál falla.
- AC-3. Given un navegador sin sesión en una ruta del panel, when una petición a `/api` responde `401` con `code` 13, then el panel lleva a `/login` y, al entrar, vuelve a esa ruta.
- AC-6. Given el compose, when se abre `http://localhost:8081`, then nginx sirve el panel con *fallback* a `index.html` y hace de proxy de `/api` y `/hubs` hacia el bff, en el mismo origen.
- AC-7. Given los componentes del panel, when se ejecutan las pruebas, then fallan si un texto de la interfaz no sale del fichero de textos con `t()` o si una clave usada no existe en él.
- AC-8. Given `tokens.css` con las tres capas de DESIGN.md, when se comprueban los CSS de `ui/`, `components/` y `pages/`, then ninguno usa un color, tamaño o espaciado literal, ni `--paleta-*` ni un nombre `-oscuro`.
- AC-9. Given la pantalla Entrar y sus primitivos (`Button`, `TextField`), when la CI compila Storybook, then cada estado tiene su historia en modo claro y oscuro con el complemento de accesibilidad, y ESLint aplica la regla de capas de AD-23.

## Implementation Notes

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | blind, edge, gap | `Login` vacía la contraseña ante cualquier error con `code`, no solo con credenciales incorrectas | low | patch | `Login.tsx:30`: comprueba `code !== undefined`; un `400` con `code` 19 también la borra, en contra de su comentario y de la fila «se conservan» |
| 2 | blind | `LoginView` marca los dos campos como inválidos ante cualquier error, también un `500` o la red caída | low | patch | `LoginView.tsx:22`: `invalid = error !== null` |
| 3 | blind | El `13` de `unauthenticated` está escrito a mano en `main.tsx` y `routes.tsx` | low | patch | `ErrorCode.Unauthenticated` ya existe en `enums.ts`, generado |
| 4 | blind, edge, gap | La configuración del `QueryClient` de `main.tsx` (redirección y reintentos) no se prueba, y las mutaciones con `401` no llevan a `/login` | medium | patch (código y pruebas) | `renderApp` crea su propio cliente sin `onError` y con `retry: false`; `main.tsx` solo usa `QueryCache` |
| 5 | blind, edge, gap | `Home` se queda en blanco si `GET /api/auth/me` falla con algo distinto del `401` con `code` 13 | medium | patch (código y pruebas) | `Home.tsx`: `if (!me) return null`; `RequireSession` solo trata el `401` |
| 6 | blind | AC-8 no comprueba los bloques `[data-tema]` de `tokens.css`, copia de los de `:root` y del modo oscuro | medium | patch (pruebas) | Si divergen, Storybook enseña otros colores y nada falla |
| 7 | blind | La regla de capas deja que `ui/` importe de `api/` | low | patch | La spec: los primitivos no conocen tipos de Holdpoint; la corrección es un patrón más |
| 8 | gap | Nada comprueba que `ui/` no importe `i18n/` ni `domain/` | low | patch (pruebas) | `catalog.test.tsx` solo prueba los patrones de `components/` y `pages/` |
| 9 | blind, edge | nginx: `/api` y `/hubs` sin barra final, `index.html` con `200` para un recurso que falta, `/hubs` sin `X-Forwarded-*` e `index.html` sin `Cache-Control` | low | patch | Tras un despliegue, un `/assets/x.js` antiguo recibe HTML y la aplicación queda en blanco; las demás son una línea cada una |
| 10 | blind | El humo de AC-6 no entra a través de `:8081` ni repite `me` con la cookie | medium | patch (pruebas) | Un fallo de la cookie detrás del proxy seguiría dando `OK AC-6` |
| 11 | blind, edge | `client.ts` falla con un `204`, porque llama a `response.json()` | low | patch | El `logout` responde `204` y la 0.6 lo usará desde el panel |
| 12 | blind | ESLint no activa `eslint:recommended` ni las reglas de hooks | low | rechazado | La spec solo pide la regla de capas |
| 13 | blind | AC-9 no ejecuta axe automáticamente y `composeStories` no ejecuta el `play` de `Focused` | low | rechazado | AC-9 pide el complemento de accesibilidad en Storybook, que está; una prueba automática con axe va más allá del criterio |
| 14 | blind, edge | `client.ts` sustituye las cabeceras de quien llama | low | rechazado | Ninguna llamada pasa cabeceras propias |
| 15 | edge | Un usuario o una contraseña solo con espacios se envía | low | rechazado | El bff responde `401` de credenciales; improbable |
| 16 | edge | `Login.module.css` usa `100vh` y `100%` | false | rechazado | Son valores de disposición, no tamaños ni espaciados del sistema de diseño |
| 17 | edge | `<title>Holdpoint</title>` de `index.html` no sale de `t()` | low | rechazado | Es el nombre del producto hasta que arranca la aplicación, que pone el título por clave |
| 18 | blind | `node:24` sin versión menor fijada y `panel` sin `healthcheck` | low | rechazado | El Stack fija Node 24; ningún servicio depende de `panel` |
| 19 | blind | Al diff le faltan la spec y `sprint-status.yaml` | false | rechazado | Son artefactos del proceso, que se actualizan al cerrar |
| 20 | blind | El `Dockerfile` compila también las pruebas con `tsc` | low | rechazado | Una prueba que no compila ya rompe la CI antes |

## Design Notes

Los criterios conservan el número de la historia 0.5; AC-2 y AC-3 cubren aquí solo la parte del panel. Modo oscuro en Storybook: `tokens.css` redefine los semánticos dentro de `@media (prefers-color-scheme: dark)` y también bajo `[data-tema="oscuro"]` (y vuelve a los claros bajo `[data-tema="claro"]`); un decorador de Storybook pinta cada historia dos veces, una en cada tema, así que cada estado tiene su versión clara y oscura sin duplicar historias. Estados de los primitivos en Storybook: `Button` normal, desactivado y con foco; `TextField` normal, con error y desactivado; Entrar inicial, enviando, credenciales incorrectas y fallo genérico. La ruta pedida viaja en el estado de la navegación hacia `/login`. Literales de AC-8: colores (`#…`, `rgb()`, `hsl()`, nombres) y longitudes con unidad (`px`, `rem`, `em`), salvo `0` y `1px` de los bordes.

## Verification

**Commands:**
- `cd src/panel && npm ci && npm run lint && npm test && npm run build && npm run build-storybook` -- expected: todo sin errores.
- `PATH=~/.dotnet:$PATH dotnet test` -- expected: todo en verde.
- `for s in tests/smoke/*.sh; do PATH=~/.dotnet:$PATH bash "$s"; done` -- expected: todos con código 0 y sin restos.
- `gitleaks git . --config .gitleaks.toml --redact` -- expected: «no leaks found».

**Manual checks (if no CLI):**
- Con el compose levantado y `.env` copiado de `.env.example`, entrar en `http://localhost:8081` como `admin` / `prueba-admin`: credenciales incorrectas muestran el mensaje; las correctas llevan a la página tras entrar.
