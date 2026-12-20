---
titulo: "Propuesta de cambio: ajustes tras la revisión de la entrega 1"
fecha: 2026-12-20
autor: "Francisco de la Puente (con bmad-correct-course)"
modo: batch
alcance: Minor
estado: aprobada y aplicada (2026-12-20); ticket nuevo #83
---

# Propuesta de cambio: ajustes tras la revisión de la entrega 1

## 1. Resumen del problema

La revisión de LIDR de la entrega 1 (`docs/entregas/`, 12 de diciembre, luz amarilla) dio por completas todas las partes obligatorias. La luz amarilla se debía al tamaño del proyecto. Propuso estos ajustes:

1. **Asegurar primero un hilo fino de extremo a extremo:** el agente declara su objetivo, pide borrar una tarea, la llamada queda retenida, la persona responsable la aprueba y se ejecuta. Con el supervisor simulado y las políticas propuestas.
2. **Un único orden de recorte.** El README y el PRD recortaban primero las historias 5 y 2. `CLAUDE.md` simplificaba antes la práctica de ingeniería. LIDR prefiere el de `CLAUDE.md`.
3. **Partir el ticket de backend del alta de servidor (#5),** que reunía la gateway, el bff, el compose y la CI.
4. **Cambiar el nombre del «porcentaje de aprobación humana».** Cuenta también las llamadas rechazadas, caducadas o canceladas, y un auditor puede entender que alguien aprobó algo que nadie aprobó.

La épica 0 ya está en `main` (pull request #81). Las épicas 1 a 5 no tienen código. El cambio solo toca documentos e Issues.

## 2. Análisis de impacto

| Elemento | Impacto |
| --- | --- |
| Épicas | Orden nuevo: 0, 1, 3, 2, 4 y 5. La 3 no necesita la 2: decide con la política propuesta de FR-7 (`delete_task`, destructiva, queda retenida). Sus pruebas escriben los ajustes en `tool_settings`, que crea la historia 1.2. Hasta la épica 4, el supervisor da «no disponible» (PRD, §7.1). No cambia ninguna historia ni ningún criterio |
| Hitos | Ninguno. Las épicas 2 y 3 siguen en «Entrega final», y la entrega 2 sigue siendo la épica 0 más la 1 |
| PRD | §7.1 (secuencia), §7.4 (orden de recorte) y el nombre del porcentaje en el glosario, UJ-4, FR-22, FR-23, SM-5 y SM-C2 |
| Arquitectura | Ninguno. El cambio de nombre llega a `docs/api.md` (`humanApprovalRate` pasa a `heldRate`) y a `docs/modelo-datos.md`. El cálculo no cambia |
| UX | `EXPERIENCE.md` y las maquetas de Sesiones y Sesión: la columna y el dato pasan a llamarse «Retenidas». Se regeneraron las dos capturas del README |
| Issues | El #5 queda solo con la gateway y se crea el #83 (bff), con el mismo hito, la misma capa y la misma historia (#3). La parte de CI del #5 se retira, porque la hizo la historia 0.2. El compose publica la gateway en `127.0.0.1:8080`, como se decidió en la revisión adversarial de la épica 0 |
| Técnico | Ninguno |

## 3. Enfoque recomendado

**Ajuste directo**, sin recortes de alcance ni marcha atrás. El esfuerzo es solo de documentación. El riesgo es bajo: adelantar la épica 3 asegura antes lo que no se recorta nunca, la aprobación en tiempo real.

## 4. Cambios aplicados

- **Orden de las épicas:**
  - `prd.md` §7.1 (secuencia y su primera viñeta);
  - `epics.md` («Lista de épicas»);
  - `sprint-status.yaml` (el bloque de la épica 3 antes que el de la 2);
  - `CLAUDE.md` (fila de la entrega final).
- **Orden de recorte:**
  - `prd.md` §7.4 tiene un paso 1 nuevo: simplificar la práctica de ingeniería que no pide el PRD (Storybook sin una historia por estado, la prueba de contrato del OpenAPI y la búsqueda de SQL en CI);
  - el README (§1.2) lo resume igual;
  - `CLAUDE.md` remite al mismo orden.
- **Nombre del porcentaje:** «porcentaje de llamadas retenidas» en:
  - `prd.md`, `epics.md`, `EXPERIENCE.md` y el README;
  - `docs/modelo-datos.md` y `docs/api.md` (`heldRate`);
  - las cuatro maquetas de sesiones («Retenidas»).
- **Ticket #5:** «1.1 [Backend] Alta del servidor en la gateway», con sus criterios repartidos. El #83 es «1.1 [Backend] Alta del servidor en el bff». La sección 6 del README muestra el #5 nuevo.

## 5. Entrega para implementar

Alcance menor: no hace falta replanificar. La próxima épica es la 1, con el #5 y después el #83. Después de la épica 1, `bmad-build` toma la épica 3 antes que la 2.
