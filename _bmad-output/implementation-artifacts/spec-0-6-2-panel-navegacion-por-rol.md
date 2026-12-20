---
title: 'Historia 0.6 (2 de 2): navegación por rol en el panel'
type: 'feature'
created: '2026-12-20'
status: 'done'
baseline_commit: '744139903277b99cb84aefce9a8a7c912b564af0'
route: 'dispatch'
review_loop_iteration: 0
context:
  - '{project-root}/_bmad-output/implementation-artifacts/epic-0-context.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md'
  - '{project-root}/_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/DESIGN.md'
---

<frozen-after-approval reason="human-owned intent — do not modify unless human renegotiates">

## Intent

**Problem:** Tras entrar, el panel enseña una página provisional igual para todos: no hay navegación por rol, ni pantalla inicial, ni «Salir», ni respuesta a una ruta de otro rol (FR-2, UX-DR5).

**Approach:** `AppShell` y `NavItem` en `ui/`, la navegación por rol con el usuario, sus roles y «Salir», la pantalla inicial del rol, «Sin permiso» en las rutas de otro rol y una página mínima para cada pantalla del menú hasta que llegue su épica; sustituye a `pages/Home`. Segunda de las dos specs de la historia 0.6 (Issue #28); cierra la historia.

## Boundaries & Constraints

**Always:** Roles de EXPERIENCE.md → «Roles y permisos en la UI»: Bandeja (`/inbox`) solo Approver; Servidores (`/servers` y `/servers/*`) y Ajustes (`/settings`) solo Admin; Sesiones (`/sessions` y `/sessions/*`) Approver o Auditor. Con varios roles se suman. Menú en el orden Bandeja, Servidores, Sesiones, Ajustes; roles mostrados en el orden de `Role`, separados por « · ». Lo que un rol no puede usar no se muestra; nada se desactiva. Textos con `t()`, sin literales fuera de `tokens.css`, un componente por carpeta con su historia y su prueba; `ui/` recibe textos y enlaces por props. Un `401` con `code` 13 sigue llevando a `/login`.

**Never:** Ni contenido de Bandeja, Servidores, Sesiones o Ajustes, ni llamadas a sus APIs. Ni el contador del título, la insignia ni las notificaciones (épica 3). Ni `/servers/new`, `/servers/{id}` ni `/sessions/{id}`. Ningún cambio en el bff.

## I/O & Edge-Case Matrix

| Scenario | Input / State | Expected Output / Behavior | Error Handling |
|----------|--------------|---------------------------|----------------|
| Admin y Approver en `/` | Lucía | Va a `/inbox`; menú Bandeja, Servidores, Sesiones, Ajustes | — |
| Auditor en `/` | `auditor` | Va a `/sessions`; menú solo Sesiones | — |
| Ruta de otro rol | `auditor` en `/settings` o `/servers/x` | «Sin permiso», con el menú visible | — |
| Ruta desconocida | `/foo` con sesión | Va a la pantalla inicial | — |
| Vuelta tras el `401` a ruta de otro rol | `auditor` pidió `/settings` | Tras entrar, «Sin permiso» | — |
| Salir | Pulsa «Salir» | `POST /api/auth/logout` y va a `/login`, sin datos del usuario anterior en caché | Si falla, va igualmente a `/login` |

**Decisiones (Francisco):**
- 2026-12-20: la historia 0.6 se divide en dos specs (bff y panel), en la misma rama; esta es la segunda.
- 2026-12-20: las cuatro páginas del menú muestran solo su `h1` hasta que llegue su épica.
- 2026-12-20: «Sin permiso» tiene el `h1` «Sin permiso», el párrafo «No tienes permiso para ver esta pantalla.» y el enlace «Ir a {Pantalla inicial}»; título «Sin permiso · Holdpoint».
- 2026-12-20: la spec se mantiene entera aunque pasa de 1600 tokens, y `pages/Home/Home.test.tsx` de la 0.5 se borra con `Home`.

</frozen-after-approval>

## Code Map

- `src/panel/src/routes.tsx` -- `RequireSession` (se conserva) y la ruta `*` con `Home`, que se sustituye.
- `src/panel/src/pages/Home/` -- se borra con su prueba; su caso (si `me` falla sin `401`, error genérico) pasa a la navegación.
- `src/panel/src/api/client.ts`, `useMe.ts`, `queryClient.ts` -- añadir `api.logout`; los roles salen de `useMe`.
- `src/panel/src/domain/enums.ts` -- `Role` (1 Admin, 2 Approver, 3 Auditor), generado; no se edita.
- `src/panel/src/i18n/es.json` -- textos nuevos: pantallas, roles, «Salir», «Sin permiso», el enlace y el título «{Pantalla} · Holdpoint».
- `src/panel/src/styles/tokens.css` -- añadir `navegacion-ancho` (184px) y los semánticos de `navegacion-elemento-activo` (DESIGN.md → Layout, Components).
- `src/panel/src/ui/Button/` -- patrón de primitivo: carpeta, CSS Module, historia y prueba.
- `src/panel/src/test/renderApp.tsx` -- monta el panel con fetch simulado. `routes.test.tsx` (AC-3 de 0.5) entra con roles `[1, 2]` y vuelve a `/inbox`: debe seguir pasando.
- `src/panel/src/catalog.test.tsx`, `i18n/i18n.test.tsx`, `styles/tokens.test.ts` -- pruebas de 0.5 (historias por estado, textos con `t()`, sin literales en CSS) que alcanzan a lo nuevo; no se modifican.
- `mockups/key-servers.html` (UX) -- `nav aria-label="Principal"`, activo con `aria-current="page"`, usuario, roles y «Salir» abajo.

## Tasks & Acceptance

**Execution:**
- [x] `src/panel/src/navigation/screens.ts` -- pantallas con ruta, clave de texto y roles; pantalla inicial y permiso de una ruta según los roles.
- [x] `src/panel/src/ui/AppShell/`, `ui/NavItem/` -- primitivos con historias (`AppShell` Default; `NavItem` Default y Active) y pruebas.
- [x] `src/panel/src/components/MainNav/` -- navegación con `t()`, usuario, roles y «Salir», con historia y prueba.
- [x] `src/panel/src/pages/{Inbox,Servers,Sessions,Settings,Forbidden}/` -- páginas mínimas y «Sin permiso».
- [x] `src/panel/src/routes.tsx`, `api/client.ts`, `i18n/es.json`, `styles/tokens.css` -- rutas con guarda de rol, `logout`, textos y tokens; borrar `pages/Home/`.
- [x] `src/panel/src/**/*.test.tsx` -- AC-4 a AC-7, filas de la matriz y catálogo de las historias nuevas.

**Acceptance Criteria:**
- AC-4. Given cada usuario de prueba, when entra, then la navegación muestra solo las pantallas de sus roles, con su `displayName`, sus roles («Administración · Responsable · Auditoría») y «Salir».
- AC-5. Given un usuario, when entra sin ruta pedida, then llega a la pantalla inicial de su rol, con el orden responsable > administrador > auditor.
- AC-6. Given un usuario, when escribe la URL de una pantalla de otro rol, then ve «No tienes permiso para ver esta pantalla.» con un enlace a su pantalla inicial.
- AC-7. Given cualquier pantalla con sesión, when se muestra, then tiene un único `h1` con su nombre y el título de la pestaña es «{Pantalla} · Holdpoint».

## Implementation Notes

- Las pruebas de las filas de la matriz se pidieron antes de Green y pasaron por rojo; «Salir» tiene dos (con el `logout` bien y con fallo).
- `api/useMe.ts` lleva `retryOnMount: false`: con `me` en error, cada observador nuevo la volvía a pedir y el layout entraba en bucle. Al entrar, `Login` guarda `me` en la caché, así que la vuelta tras el `401` no cambia.
- Cambio en una prueba de la 0.5, aprobado por Francisco el 2026-12-20: `Login.matrix.test.tsx` espera ahora la pantalla inicial del rol (`/servers`, «Servidores») en lugar de la página provisional.
- Cambios de pruebas tras la revisión, aprobados por Francisco el 2026-12-20: elemento activo del menú con `aria-current`, y un único `h1` «Holdpoint» y su título en el estado de error de `me`.

## Spec Change Log

## Review Triage Log

| # | Capa | Hallazgo | Veredicto | Ruta | Evidencia |
| --- | --- | --- | --- | --- | --- |
| 1 | gap | Nada prueba qué elemento del menú lleva `aria-current="page"`, ni en subrutas | medium | patch (pruebas) | Solo `NavItem.test.tsx` lo comprueba, con `active` pasado a mano |
| 2 | gap, edge, blind | El estado de error de `me` perdió la comprobación del `h1` y no pone el título de la pestaña | medium | patch (código y pruebas) | La `Home` borrada ponía `t('app.name')`; `SessionLayout` no lo hacía y `MainNav.test.tsx` no mira el `h1` |
| 3 | edge, blind | «Salir» vacía la caché sin esperar a que la navegación termine, y el comentario dice que la sesión ya no sirve si el `logout` falla | low | patch | `navigate` no se esperaba; con el `logout` fallido la cookie sigue valiendo |
| 4 | edge | Un refresco de `me` en segundo plano que falla sin `401` sustituye la pantalla por el error aunque haya datos | low | patch | `isError` es cierto con datos en caché tras un refresco fallido; basta con `isError && !me` |
| 5 | blind | Con 1024 px de ventana sale barra horizontal: el mínimo está en el contenido y la navegación suma 184 px | low | patch | `AppShell.module.css`: `min-width` en `.main`; pasa a `.shell` |
| 6 | edge, blind | Un usuario sin roles ve una pantalla en blanco | false | rechazado | `UserStore` del bff no arranca con un usuario sin roles |
| 7 | blind, edge | `/servers/*` y `/sessions/*` frente a `/inbox/x` y `/settings/x`, que van a la pantalla inicial | false | rechazado | Lo fija la spec: solo Servidores y Sesiones tienen subrutas; el resto son rutas desconocidas |
| 8 | blind, edge | Con `retryOnMount: false`, tras un fallo de `me` no hay forma de reintentar sin recargar | low | rechazado | Igual que la `Home` de 0.5, que tampoco reintentaba; un «Reintentar» añade interfaz |
| 9 | blind | Doble clic en «Salir» manda dos `logout` | low | rechazado | El segundo responde `401` y se ignora; el arreglo añade estado |
| 10 | blind, edge | `roleText` repite el mapa de roles y un rol desconocido deja un « · » suelto | low | rechazado | El bff no admite roles desconocidos; cosmético |
| 11 | edge | `/Inbox` (mayúsculas) no marca el elemento activo | low | rechazado | Improbable; el arreglo añade normalización |
| 12 | blind | La prueba de «Salir» espera 200 ms fijos y no mira la caché directamente | low | rechazado | Pasa de forma estable; solo calidad de la prueba |
| 13 | blind | `MainNav.test.tsx` prueba el estado de error del layout, no `MainNav` | low | rechazado | Cosmético: es dónde vive el caso |
| 14 | blind | El diff no incluye la spec y no toca `queryClient.ts`, que nombra el Code Map | false | rechazado | La spec es un artefacto del proceso; el Code Map lo cita como referencia, no como cambio obligatorio |
| 15 | blind | Las cuatro páginas mínimas repiten el mismo componente | low | rechazado | Son provisionales hasta su épica |
| 16 | secrets | Sin hallazgos | — | — | — |

## Design Notes

Las rutas con sesión cuelgan de un *layout* con `AppShell` y `MainNav`, y el contenido va en `<main>`. `/` y cualquier ruta desconocida redirigen a la pantalla inicial. Una ruta de otro rol muestra `Forbidden` dentro del mismo *layout*, sin cambiar la URL. Mientras `me` carga no se pinta nada. Si falla sin un `401` con `code` 13, el contenido muestra el error genérico de `errorText`, sin elementos en la navegación. Las etiquetas de rol van en `es.json` por número de `Role`. «Salir» es un botón al pie de la navegación: llama a `logout`, vacía la caché de consultas (`queryClient.clear()`) y navega a `/login` sin ruta de vuelta. Las pruebas nuevas no editan las de 0.5: el catálogo de las historias nuevas va en su propio fichero.

## Verification

**Commands:**
- `cd src/panel && npm run lint && npm test && npm run build && npm run build-storybook` -- expected: todo sin errores.
- `PATH=~/.dotnet:$PATH dotnet test` -- expected: todo en verde.
- `PATH=~/.dotnet:$PATH bash tests/smoke/0-5-AC6_panel_en_8081.sh` -- expected: código 0.

**Manual checks (if no CLI):**
- Con el compose levantado, entrar como `todo`, `admin`, `responsable` y `auditor`: cada uno ve su menú y su pantalla inicial; `auditor` en `/settings` ve «Sin permiso»; «Salir» vuelve a `/login`.
