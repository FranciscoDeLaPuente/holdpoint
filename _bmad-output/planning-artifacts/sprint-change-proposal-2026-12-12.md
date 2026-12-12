---
titulo: "Propuesta de cambio: E2E de navegador con Playwright"
fecha: 2026-12-12
autor: "Francisco de la Puente (con bmad-correct-course)"
modo: batch
alcance: Minor
estado: aprobada y aplicada (2026-12-12), con los ajustes de 4.6; ticket nuevo #79
---

# Propuesta de cambio: E2E de navegador con Playwright

## 1. Resumen del problema

La prueba de extremo a extremo de la historia 3.8 (SM-1) aprueba la llamada retenida por la API del bff (`POST /api/calls/{id}/approve`). Ninguna prueba automática recorre el panel: la aprobación desde la Bandeja solo la cubren las pruebas de Vitest de sus componentes y la comprobación manual de la demo. La lección 1 de LIDR pide al menos un E2E «como lo usaría alguien de verdad».

Francisco decidió el 2026-12-01 añadir un E2E de navegador que apruebe desde la Bandeja, pero después de la entrega 1, para no arriesgar su fecha. La entrega 1 se envió el 3 de diciembre y todavía no hay código, así que el cambio solo toca documentos e Issues.

## 2. Análisis de impacto

| Elemento | Impacto |
| --- | --- |
| Épicas | Solo la épica 3. La historia 3.8 gana un criterio y la capa Frontend. No cambia el orden ni el hito (Entrega final) |
| Otras historias | Ninguna. La Bandeja (3.4 y 3.5) ya tiene el botón «Aprobar» con un clic y sin confirmación (EXPERIENCE.md), que es lo que usa la prueba |
| PRD | SM-1 dice hoy que la aprobación desde la Bandeja la cubren solo las pruebas del panel. Queda desfasado (ver 4.6) |
| Arquitectura | Una fila nueva en Stack y una frase en la convención «Pruebas». No cambia ninguna AD ni el Structural Seed: la prueba vive en el mismo `tests/Holdpoint.E2E` |
| UX | Ninguno |
| Técnico | Una dependencia de pruebas (Microsoft.Playwright con Chromium) y su instalación en el trabajo de E2E de CI, solo en Linux. Sin código de producción |
| Entrega 2 | Ninguno: la 3.8 es de la entrega final |

## 3. Enfoque recomendado

**Ajuste directo** dentro del plan, sin recortes ni marcha atrás.

- **Playwright para .NET** (`Microsoft.Playwright` 1.66.0), en el mismo proyecto xUnit `tests/Holdpoint.E2E`. El agente de guion fijo y el navegador comparten la misma prueba: el agente deja la llamada retenida y el navegador la aprueba. Así no hace falta un segundo proyecto ni otro ejecutor de pruebas (Node) en CI.
- **Solo Chromium**, sin modo visible, contra el panel publicado en `localhost:8081`.
- **Localizadores por rol y nombre accesible** (`GetByRole(AriaRole.Button, new() { Name = "Aprobar" })`), igual que Testing Library y sin `data-testid`. Si la prueba no encuentra el botón, falla también la accesibilidad.
- **La aprobación por la API (AC-2) se queda** como está: es la que comprueba los 70 s de espera con progreso. La del navegador aprueba en cuanto la petición aparece en la Bandeja.

Esfuerzo: un ticket más, pequeño (unas horas). Riesgo bajo: si se complica, se cae este criterio y la 3.8 vuelve a quedar como está hoy, sin tocar el núcleo.

## 4. Cambios propuestos

### 4.1 Arquitectura: tabla Stack

Fichero: `_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md`, sección «Stack».

Se añade una fila después de la de Testcontainers:

```
| Microsoft.Playwright (Chromium, en `tests/Holdpoint.E2E`) | 1.66.0 |
```

### 4.2 Arquitectura: convención «Pruebas»

Misma ruta, tabla de convenciones, fila «Pruebas».

ANTES:

> Las de extremo a extremo, contra el compose: su cliente MCP envía `progressToken` y aplica un límite de 60 s que el progreso reinicia, y SM-1 aprueba pasados 70 s o más.

DESPUÉS:

> Las de extremo a extremo, contra el compose: su cliente MCP envía `progressToken` y aplica un límite de 60 s que el progreso reinicia, y SM-1 aprueba pasados 70 s o más. Una de ellas aprueba desde la Bandeja del panel con Playwright para .NET (Chromium, en el mismo `tests/Holdpoint.E2E`), con localizadores por rol y nombre accesible, sin `data-testid`.

Se ajusta también el comentario del Structural Seed:

- ANTES: `Holdpoint.E2E/                # agente con guion fijo contra el compose: SM-1, SM-2`
- DESPUÉS: `Holdpoint.E2E/                # agente con guion fijo y Playwright contra el compose: SM-1, SM-2`

### 4.3 Épicas: historia 3.8

Fichero: `_bmad-output/planning-artifacts/epics.md`.

Línea de metadatos:

- ANTES: `**Milestone:** Entrega final · **Covers:** SM-1 (FR-11, FR-13, FR-14, FR-16) · **AD:** AD-5, convención «Pruebas» · **Layers:** Backend`
- DESPUÉS: `**Milestone:** Entrega final · **Covers:** SM-1 (FR-11, FR-13, FR-14, FR-16) · **AD:** AD-5, convención «Pruebas» · **Layers:** Backend, Frontend`

Criterio nuevo, después de AC-5:

> - **AC-6.** **Given** el compose con el servidor de ejemplo registrado y la llamada a `delete_task` del agente retenida **When** un responsable entra en el panel con un navegador (Playwright), abre la Bandeja y pulsa «Aprobar» en esa petición **Then** el agente recibe el resultado del servidor, y la petición pasa a «Resueltas» como aprobada, con el nombre del responsable.

En la lista de requisitos técnicos, convención «Pruebas»:

- ANTES: `E2E contra el compose (SM-1, SM-2)`
- DESPUÉS: `E2E contra el compose (SM-1, SM-2), con una aprobación desde la Bandeja con Playwright`

AC-5 no cambia: «corre `tests/Holdpoint.E2E`» ya incluye la prueba del navegador.

### 4.4 Issues de GitHub

- **#63 (historia 3.8):** se añade AC-6 en «Criterios de aceptación» y se cambia `**Layers:** Backend` por `**Layers:** Backend, Frontend`.
- **Ticket nuevo**, sub-issue de #63, tipo `Ticket`, campo «Capa» = Frontend, hito «Entrega final», añadido al Project «Holdpoint» en Todo:

  **Título:** `3.8 [Frontend] Prueba de extremo a extremo que aprueba desde la Bandeja`

  **Qué hacer:**
  - Añadir `Microsoft.Playwright` 1.66.0 a `tests/Holdpoint.E2E` y una clase de prueba que, con el mismo compose y el mismo agente de guion fijo del ticket Backend, deje retenida una llamada a `delete_task`.
  - Con Chromium sin ventana, entrar en `http://localhost:8081` con el responsable de `.env.example`, abrir la Bandeja y pulsar «Aprobar» en la petición de `delete_task`, localizada por rol y nombre accesible.
  - Comprobar que el agente recibe el resultado del servidor y que la petición pasa a «Resueltas» como aprobada, con el nombre del responsable.
  - En el workflow de E2E de CI (solo Linux), instalar Chromium con sus dependencias (`playwright.ps1 install --with-deps chromium`) antes de ejecutar las pruebas, y guardar la traza de Playwright como artefacto si falla.

  **Ficheros y carpetas:** `tests/Holdpoint.E2E/`, `.github/workflows/`.

  **Criterios de aceptación:** AC-6 de la historia #63, y AC-5 en la parte del navegador.

  **Cómo se prueba:** es la propia prueba (TDD): la escribe antes el subagente aislado y falla mientras la Bandeja o la aprobación no están.

  **Depende de:** el ticket Backend de la 3.8 (#64) y los Frontend de la 3.4 (#52) y la 3.5 (#55).

### 4.5 README, sección 2.6 «Tests»

ANTES (viñeta «Extremo a extremo»):

> … y una llamada directa al servidor de ejemplo falla (SM-2). La aprobación desde la pantalla del panel no la recorre una prueba automática: la cubren las pruebas de Vitest de la Bandeja y la misma comprobación hecha a mano con Claude Code en la demo.

DESPUÉS:

> … y una llamada directa al servidor de ejemplo falla (SM-2). Otra prueba recorre el panel como lo haría una persona: con Playwright y Chromium, un responsable entra, abre la Bandeja y aprueba la llamada retenida del agente, que recibe el resultado.

### 4.6 Ajustes derivados, fuera del alcance cerrado (necesitan tu visto bueno)

Sin ellos, otros documentos contradirían el cambio:

1. **PRD, SM-1:** donde dice «La aprobación desde la Bandeja la cubren además las pruebas del panel», pondría «La aprobación desde la Bandeja la recorre además una prueba de extremo a extremo con navegador (historia 3.8, AC-6)».
2. **README, sección 2 (stack):** en «Pruebas con xUnit v3, Testcontainers, Vitest y Testing Library», añadir «y Playwright».
3. **README, sección 6:** «46 tickets en total» pasa a «47 tickets en total».

## 5. Traspaso para la implementación

**Alcance: Minor.** Solo cambian documentos e Issues; no hay código. Lo aplica el agente de desarrollo (esta misma sesión) en una rama `docs/e2e-playwright`, integrada con `git merge --no-ff`, con `Refs #63` en el commit.

**Cuenta como hecho cuando:**

- La arquitectura, `epics.md` y el README (y el PRD, si se aprueba 4.6) dicen lo mismo sobre el E2E de navegador.
- #63 tiene AC-6 y la capa Frontend, y el ticket nuevo existe como sub-issue de #63, con su tipo, su capa, su hito y en el Project.
- `sprint-status.yaml` no cambia: la historia 3.8 sigue en `backlog`.
- La memoria del proyecto que apuntaba este cambio pendiente se borra.
