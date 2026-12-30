---
titulo: "Propuesta de cambio: la credencial, opcional en el alta"
fecha: 2026-12-30
autor: "Francisco de la Puente (con bmad-correct-course)"
modo: batch
alcance: Minor
estado: aprobada (2026-12-30)
---

# Propuesta de cambio: la credencial, opcional en el alta

## 1. Resumen del problema

FR-3 exige una credencial para registrar un servidor. Al probar con servidores MCP reales se vio que varios no la piden (Microsoft Learn, Context7 y DeepWiki): había que inventarse una, que además se enviaba al servidor (Issue #96).

## 2. Análisis de impacto

| Elemento | Impacto |
| --- | --- |
| PRD | FR-3: la credencial pasa a ser opcional |
| Épicas e historias | Épica 1. Historia 1.1: AC-3, AC-7 y AC-8. Historia 1.2: AC-3. Se hace antes de la 1.2 |
| Arquitectura | AD-10: sin credencial no hay cabecera `Authorization` ni valor cifrado. Las capas y la propiedad de los datos no cambian |
| UX | Textos del alta y del código 22; «Sin credencial» en la ficha |
| API y datos | `credential` opcional; `hasCredential` puede ser `false`; `credential_encrypted` admite `NULL` y hay una columna generada, `has_credential` |
| Código | Migración `V004`, gateway, bff y panel |
| Pruebas congeladas | Tres pruebas y dos contratos: la tabla está en `spec-96-credencial-opcional.md` |

## 3. Enfoque recomendado

**Ajuste directo.** No se añade otro tipo de autenticación ni la edición de la credencial, que siguen fuera del MVP.

**Riesgo:** bajo. Tras un alta fallida la credencial se vacía y «Registrar» queda activo, así que se puede reintentar sin ella. Se acepta: lo normal es que el servidor que la pida la rechace, y el panel avisa bajo el campo de que la credencial se ha borrado. Un servidor que solo la exija al usar sus herramientas quedaría registrado sin ella.

## 4. Traspaso

Alcance menor: implementación directa con TDD y revisión, en `task/96-credencial-opcional`.
