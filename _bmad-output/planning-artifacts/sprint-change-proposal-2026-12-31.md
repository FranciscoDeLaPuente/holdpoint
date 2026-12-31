---
titulo: "Propuesta de cambio: la épica 2 completa y antes que la épica 3"
fecha: 2026-12-31
autor: "Francisco de la Puente (con bmad-correct-course)"
modo: batch
alcance: Moderate
estado: aprobada y aplicada (2026-12-31)
---

# Propuesta de cambio: la épica 2 completa y antes que la épica 3

## 1. Resumen del problema

La épica 1 se cerró el 31 de diciembre, con la historia 1.3 incluida, antes del fin de semana del 2 y 3 de enero que tenía reservado. Francisco decide aprovecharlo: hacer la épica 2 completa, como en el plan inicial, y hacerla ya.

## 2. Análisis de impacto

| Elemento | Impacto |
| --- | --- |
| Historia 2.2 | Recuperada con sus cinco criterios, sin cambios. FR-8 y el recálculo de la política propuesta salen de las líneas futuras |
| Orden de las épicas | 0, 1, 2, 3, 4 y 5. Deja sin efecto el cambio del 20 de diciembre |
| Código y base de datos | Nada que rehacer: `tool_settings` ya tiene las dos columnas y el bff puede escribir en ella |
| Arquitectura, UX, `docs/api.md` y modelo de datos | Ninguno: nunca dejaron de recoger FR-8 |
| Issues | #37, #38 y #39 se reabren |

No cambian el corte de la entrega 2 (PRD, §7.1), las fechas, los hitos ni los demás recortes del 25 de diciembre. Storybook sigue con una historia por componente, también en la 2.2, aunque su ticket #39 pida una por estado.

## 3. Enfoque recomendado

Ajuste directo del backlog. Las historias 2.1 y 2.2 son cortas y muy parecidas: un endpoint en el bff y un selector en la ficha del servidor.

**Riesgo:** la épica 3 es el núcleo y la más larga, y empieza después. La 3.1 estaba prevista para el fin de semana del 2 y 3 de enero. El punto de control sigue siendo el del 25 de diciembre: si el 17 de enero la 3.5 no está hecha, se recortan la 3.6 y la 3.7. Si la épica 2 no está terminada al acabar ese primer fin de semana, se deja la 2.2 y se pasa a la 3.

## 4. Cambios aplicados

- `prd.md`: FR-8 sin la nota de recorte; reparto y secuencia en §7.1; una línea futura menos en §7.3; el paso 3 deshecho en §7.4.
- `epics.md`: mapa de cobertura, orden, lo que cubre la épica 2 y la historia 2.2.
- `sprint-status.yaml`: la épica 2 antes que la 3, con la 2.2 en `backlog`.
- `README.md` y `CLAUDE.md`: funcionalidades, orden y recortes.

## 5. Entrega para implementar

La siguiente historia es la 2.1, con `bmad-build`, en una rama `task/` desde la rama de la épica 2 (Issue #33).
