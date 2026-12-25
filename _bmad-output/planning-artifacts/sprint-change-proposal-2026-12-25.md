---
titulo: "Propuesta de cambio: replanificación con las fechas finales de LIDR"
fecha: 2026-12-25
autor: "Francisco de la Puente (con bmad-correct-course)"
modo: batch
alcance: Moderate
estado: aprobada y aplicada (2026-12-25)
---

# Propuesta de cambio: replanificación con las fechas finales de LIDR

## 1. Resumen del problema

El 21 de diciembre, LIDR publicó las fechas del proyecto final en el campus del curso (el aviso no se sube al repositorio: es material del curso):

- **Código funcional: 22 de enero de 2027.** Es una fecha de referencia, no un hito obligatorio, y coincide con nuestra entrega 2.
- **Entrega final: 11 de febrero de 2027**, al final del día.
- Se valora la claridad, la coherencia y el criterio, no la complejidad. Lo que más se evalúa es el enfoque y cómo se usa la IA.

Francisco dedica los fines de semana: unos 14 días de trabajo hasta el 11 de febrero. La épica 0 (7 historias) llevó unos 4 días. Quedan 18 historias, casi todas más pesadas, y sin recortes no caben con seguridad.

## 2. Análisis de impacto

| Elemento | Impacto |
| --- | --- |
| Historia 2.2 | Recortada. FR-8 (corregir la clasificación) y el recálculo de la política propuesta pasan a líneas futuras. La columna `classification_override` de `tool_settings` (historia 1.2) se queda sin uso |
| Historia 5.2 | Simplificada a una lista plana de eventos, sin la línea de tiempo agrupada por llamada, sin plegado y sin eventos en directo (AC-3, AC-5 y AC-7 reescritos). La UX conserva la maqueta de la línea de tiempo como referencia |
| Storybook (AD-23) | Una historia por componente con sus variantes principales, no una por estado |
| Historias 1.3, 3.6 y 3.7 | Al final de la cola de su épica. Se recortan si no da tiempo; no tocan el flujo central |
| PRD | FR-8 recortado; §7.1, la épica 2 cubre FR-6 (y FR-7 en la marca); §7.3, dos líneas futuras nuevas; §7.4, los pasos 1 a 3 aplicados |
| README | Las tres historias mostradas pasan a ser 1.1, 3.5 y 4.1 (el supervisor, que la revisión de la entrega 1 echaba en falta), y la 5.2 sale. Se actualizan las funcionalidades y el orden de recorte |
| Issues | #37, #38 y #39 (historia 2.2) se cierran como no planificados. #76, #77 y #78 (historia 5.2), #11 (1.3), #56 (3.6) y #60 (3.7) reciben un comentario con el cambio |
| Arquitectura | Ninguno |

## 3. Enfoque recomendado

**Recorte previsto (PRD, §7.4, pasos 1 a 3)**, más una cola de historias recortables. La aprobación en tiempo real y el supervisor, Ollama incluido (4.3), no se tocan.

Calendario por fines de semana:

| Fin de semana | Objetivo |
| --- | --- |
| 26-27 dic | Épica 1: 1.1 (gateway, #5; bff, #83; panel) y 1.2 |
| 2-3 ene | Cierre de la épica 1 (1.3 si da tiempo), revisión y pull request. Épica 3: 3.1 |
| 9-10 ene | 3.2 y 3.3 |
| 16-17 ene | 3.4 y 3.5 |
| 22 ene | Rama `feature/entrega-2-fpg` desde `main`, con las épicas 0 y 1, y el Typeform |
| 23-24 ene | 3.8 (E2E de SM-1), 3.6 y 3.7 si da tiempo, revisión y pull request de la épica 3. Épica 2: 2.1 |
| 30-31 ene | Épica 4: 4.1 y 4.2. Épica 5: 5.1 y 5.2 en lista plana |
| 6-7 feb | 4.3 (Ollama y medición) el sábado. El domingo, sin código nuevo: README, `Prompts.md` y vídeo |
| 8-11 feb | Revisión final, rama `final-project-fpg` y Typeform antes del final del día 11 |

**Riesgo:** sigue siendo justo. Si el 17 de enero la 3.5 no está hecha, se recortan del todo la 1.3, la 3.6 y la 3.7, y la 4.3 se queda con la medición mínima de SM-3 y SM-C1.

## 4. Cambios aplicados

- `prd.md`: nota de recorte en FR-8, tabla de §7.1, dos líneas futuras en §7.3 y los pasos aplicados en §7.4.
- `epics.md`:
  - la historia 2.2, recortada;
  - la 5.2, con AC-3, AC-5 y AC-7 para la lista plana;
  - las 1.3, 3.6 y 3.7, al final de la cola;
  - la convención de componentes sin una historia de Storybook por estado;
  - el mapa de cobertura y lo que cubre la épica 2.
- `sprint-status.yaml`: la 2.2 queda fuera (comentada) y la 3.6 y la 3.7 pasan detrás de la 3.8.
- `README.md`: funcionalidades, orden de recorte aplicado, la pantalla Sesión y la historia 4.1 en lugar de la 5.2.
- `CLAUDE.md` y `docs/plan-arranque.md`: fechas de las entregas.

## 5. Entrega para implementar

Alcance moderado: se reorganiza el backlog sin replanificar la arquitectura. La siguiente historia es la 1.1, con `bmad-build`, en `epic/2-registrar-un-servidor`.
