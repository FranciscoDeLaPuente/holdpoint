---
title: 'Historia 0.6 (2 de 2): navegación por rol en el panel'
type: 'feature'
created: '2026-12-20'
status: 'draft'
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

</frozen-after-approval>

## Code Map

- `src/panel/src/routes.tsx` -- `RequireSession` y la ruta `*` con `Home`, que se sustituye; borrar `pages/Home/`.
- `src/panel/src/api/client.ts`, `useMe.ts` -- añadir `api.logout`; los roles salen de `useMe`.
- `src/panel/src/i18n/es.json`, `styles/tokens.css` -- textos nuevos; `navegacion-ancho` (184px) y `navegacion-elemento-activo` de DESIGN.md.
- `src/panel/src/test/renderApp.tsx`, `routes.test.tsx`, `catalog.test.tsx` -- ayudante, pruebas de rutas y catálogo de historias (`requiredStories`).
- `mockups/key-servers.html` (UX) -- `nav aria-label="Principal"`, activo con `aria-current="page"`, usuario, roles y «Salir» abajo.

## Tasks & Acceptance

**Acceptance Criteria:**
- AC-4. Given cada usuario de prueba, when entra, then la navegación muestra solo las pantallas de sus roles, con su `displayName`, sus roles («Administración · Responsable · Auditoría») y «Salir».
- AC-5. Given un usuario, when entra sin ruta pedida, then llega a la pantalla inicial de su rol, con el orden responsable > administrador > auditor.
- AC-6. Given un usuario, when escribe la URL de una pantalla de otro rol, then ve «No tienes permiso para ver esta pantalla.» con un enlace a su pantalla inicial.
- AC-7. Given cualquier pantalla con sesión, when se muestra, then tiene un único `h1` con su nombre y el título de la pestaña es «{Pantalla} · Holdpoint».

## Implementation Notes

## Spec Change Log

## Review Triage Log
