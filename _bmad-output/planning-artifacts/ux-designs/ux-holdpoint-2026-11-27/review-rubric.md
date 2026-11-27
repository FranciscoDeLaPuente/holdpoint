# Revisión de la pareja DESIGN.md + EXPERIENCE.md: Holdpoint

Lente: rubric walker (`references/validate.md`, pasadas 1 y 2). Revisado el 2026-11-27 contra el memlog (con sus `override`), el PRD (con el cambio de FR-2 ya aplicado en el árbol de trabajo) y la especificación de DESIGN.md. Calibración: TFM, solo las cinco historias (FR-1 a FR-23); no se propone nada fuera de ese alcance.

Severidades: **bloqueante** (un consumidor no puede construir sin preguntar), **importante** (se construiría mal o se incumple el suelo de accesibilidad declarado), **menor** (pulido o coherencia sin impacto real en la construcción).

## Veredicto general

La pareja es sólida y coherente con el memlog: todas las decisiones, incluido el `override` de las notificaciones, están recogidas; los tokens referenciados existen; los FR del panel están cubiertos y los cuatro recorridos tienen protagonista, pasos, momento culminante y fallo. No hay bloqueantes. Los problemas importantes son de accesibilidad (la opacidad de las resueltas y los bordes de los controles incumplen el AA que el propio documento declara «comprobado») y de piezas sin especificar que sí usan las historias: Ajustes, la marca «propuesta/manual», el resalte de `?call={id}` y el foco cuando una fila deja de estar pendiente.

Recuento: **0 bloqueantes, 8 importantes, 14 menores.**

## 1. Cobertura de recorridos: fuerte

Comprobado: UJ-1 a UJ-4 del PRD, con nombres literales, protagonista, pasos numerados, momento culminante y camino de fallo; Ajustes sin recorrido como hueco aceptado (memlog, línea 25).

### Hallazgos
- **menor** UJ-3 no tiene camino de fallo, aunque el PRD tiene uno natural (supervisor sin respuesta → «? No disponible», FR-19) (EXPERIENCE §Key Flows, UJ-3). *Arreglo:* añadir «Fallo: si el supervisor no responde, la fila llega con «? No disponible» y se decide igual».

## 2. Completitud de tokens: adecuada

Comprobado: los 32 colores (16 pares claro/oscuro, todos con hex), las 9 tipografías, `rounded`, `spacing` y las 25 entradas de `components`; todas las referencias `{…}` de la prosa de DESIGN.md y las tres de EXPERIENCE.md (`{components.fila-peticion-urgente}`, `{components.insignia-contador}`, `{colors.acento}`) resuelven. Recalculé los contrastes declarados y coinciden (15,2; 15,5; 5,5; 6,2; 5,1-7,4; 5,7; 6,4).

### Hallazgos
- **importante** `fila-peticion-resuelta` lleva `opacity: '0.7'`, que baja el contraste por debajo de AA en texto de 12-13 px: tenue sobre fondo 2,96:1, `encaja` 3,04:1, tenue sobre `codigo-fondo` 2,88:1 (oscuro: tenue 3,60:1, `no-encaja` 4,21:1) (DESIGN, frontmatter `components.fila-peticion-resuelta`). *Arreglo:* quitar la opacidad; el «gris» de las resueltas sale de fondo transparente, borde discontinuo y texto en `texto-tenue`, que ya da 5,5:1.
- **importante** `borde` da 1,27-1,41:1 y es el único límite visible de `campo-texto`, de los selectores (que usan su estilo) y de `boton-secundario` sobre `superficie`; incumple WCAG 1.4.11 y contradice la frase «ningún control depende solo del borde» (DESIGN §Colors y frontmatter). *Arreglo:* añadir `borde-control: '#7C8591'` (3,7:1 sobre superficie) y `borde-control-oscuro: '#646D78'` (3,4:1) y usarlo en `campo-texto`, selectores y `boton-secundario`.
- **importante** El foco «en `{colors.acento}` sobre todo control» es invisible en `boton-principal`, cuyo fondo es el acento (1:1); no hay token de foco con grosor ni separación (EXPERIENCE §Accessibility Floor; DESIGN frontmatter). *Arreglo:* añadir a DESIGN un componente `foco` («contorno de 2px en `{colors.acento}` con 2px de separación») y citarlo desde EXPERIENCE.
- **menor** `peticion-relleno: 10px 12px` es un valor compuesto y `peticion-hueco: 9px` y `10px` se salen de la «escala de 4 px» que declara Layout (DESIGN frontmatter `spacing`, §Layout & Spacing). *Arreglo:* usar `{spacing.2}`/`{spacing.3}` (8 y 12 px) o decir en Layout que la petición es la excepción a la escala.
- **menor** Algunos valores de token son prosa, no valores (`indicator: 'barra interior de 2px en {colors.acento}'`, `icon`, `opacity`), y el indicador «En vivo» y la banda «Reconectando» no tienen entrada en `components` (DESIGN frontmatter). *Arreglo:* aceptable para el TFM; como mínimo, crear `indicador-en-vivo` y `indicador-reconectando` con sus `foreground`.

## 3. Cobertura de componentes: adecuada

Comprobado cada componente nombrado en ambos documentos contra DESIGN §Components (visual) y EXPERIENCE §Component Patterns (comportamiento).

### Hallazgos
- **importante** La marca «propuesta»/«manual» del selector de política, de la que dependen FR-7, FR-8 y el momento culminante de UJ-1, no tiene anatomía visual (EXPERIENCE §Component Patterns, selector; DESIGN §Components, selector). *Arreglo:* en DESIGN, «junto al selector, «propuesta» o «manual» en `{typography.meta}` y `{colors.texto-tenue}`, sin color de estado».
- **importante** El resalte de la llamada de `?call={id}` (UJ-2, paso 3) solo se define como «se resalta con el foco», que desaparece en cuanto se hace clic en otro sitio, y DESIGN no lo especifica (EXPERIENCE §Component Patterns, fila de petición; §State Patterns «Llamada de la notificación ya resuelta»). *Arreglo:* añadir una variante `fila-peticion-resaltada` (borde de 2px en `{colors.acento}`) que dura hasta que se decide o se sale de la Bandeja, además de llevar el foco a la fila.
- **menor** Piezas que EXPERIENCE usa y DESIGN no dibuja: campo de motivo y confirmación en línea, botón «Activar avisos» y el texto «Avisos del navegador desactivados», banda «Sin conexión en tiempo real», filas esqueleto, marca «Error de herramienta» de la línea de tiempo y las tablas de Servidores, Servidor y Sesiones. *Arreglo:* una línea por pieza en DESIGN §Components, reutilizando tokens existentes (p. ej. «la confirmación en línea va bajo la barra de acciones, en `superficie` con `bloque-codigo` para el texto; botones `boton-principal` y `boton-secundario`»).
- **menor** `{rounded.lg}` se reserva «para diálogos», pero el panel no tiene diálogos: las confirmaciones son en línea (DESIGN §Shapes; EXPERIENCE §Interaction Primitives). *Arreglo:* quitar `lg` o reasignarlo a la confirmación en línea.
- **menor** Insignia de veredicto, etiqueta de política, estado de la llamada y navegación tienen fila en DESIGN pero no en EXPERIENCE §Component Patterns; su comportamiento está repartido en la fila de petición y en Roles (EXPERIENCE §Component Patterns). *Arreglo:* aceptable; si se toca, una fila conjunta «Insignias de veredicto, política y estado: solo lectura, siempre icono + texto».
- **menor** El icono «⏱» significa a la vez «urgente» y «caducada» (DESIGN frontmatter `cuenta-atras-urgente` y `estado-caducada`). *Arreglo:* mantener «⏱» para urgente y usar otro para caducada (p. ej. «⌛»), o aceptarlo porque siempre va con texto.

## 4. Cobertura de estados: adecuada

Comprobado por pantalla: vacío, carga, error, sin conexión, sin permiso, foco y los estados de la llamada retenida (pendiente, urgente, aprobada, rechazada, caducada, cancelada, ya resuelta por otro).

### Hallazgos
- **importante** Ajustes (`/settings`, FR-16: «el administrador puede cambiar» la espera máxima) no tiene ningún patrón: ni control, ni unidad, ni validación, ni forma de guardar. El hueco aceptado en el memlog es el recorrido, no el comportamiento (EXPERIENCE §Information Architecture, fila Ajustes; §Component Patterns). *Arreglo:* una fila en Component Patterns: «Espera máxima: campo numérico en minutos; se guarda al cambiar como los selectores, con «✔ Guardado»; si el valor no es válido, error junto al campo; afecta a las llamadas retenidas que lleguen después».
- **importante** Pérdida de foco: EXPERIENCE solo trata el caso «ya resuelta por otro» con el campo de motivo abierto, y manda devolver el foco «al botón que lo abrió», que ya no existe cuando la fila pasa a «Resueltas». Tampoco cubre la caducidad o la cancelación por el agente con el motivo o la confirmación de «Aprobar para toda la sesión» abiertos (EXPERIENCE §State Patterns FR-14; §Accessibility Floor). *Arreglo:* «Si la fila sale de las pendientes por cualquier motivo mientras hay un campo o una confirmación abiertos, se cierran, el foco pasa a la fila en «Resueltas» y la región `aria-live` anuncia su estado».
- **menor** Estados sin tratar en pantallas que sí existen: `/servers/{id}` o `/sessions/{id}` inexistentes, fallo de «Volver a leer herramientas», campos obligatorios vacíos en el alta, sesión en curso en `/sessions/{id}` (¿se actualiza sola?) y vuelta a `/inbox?call={id}` tras entrar si la sesión del panel había caducado (EXPERIENCE §State Patterns). *Arreglo:* una línea para cada uno; por ejemplo, «Sesión en curso: no se actualiza sola; las llamadas pendientes aparecen como «pendiente»» y «Tras entrar se vuelve a la ruta pedida si el rol la permite».
- **menor** «Conexión en tiempo real perdida» es «Global», pero el indicador «En vivo» solo vive en la cabecera de la Bandeja, y el contador del título y la insignia, visibles en todas las pantallas, también dependen de esa conexión (EXPERIENCE §State Patterns frente a §Component Patterns). *Arreglo:* decir que fuera de la Bandeja la pérdida de conexión solo se ve en la insignia (p. ej. sin número) o mover el indicador a la navegación.
- **menor** La línea de tiempo enumera «veredicto (o «Sin supervisor: solo lectura»)», pero una llamada bloqueada por política no pasa por el supervisor y no es de solo lectura (EXPERIENCE §Component Patterns, línea de tiempo; PRD §4.5, regla 1). *Arreglo:* «… veredicto (o «Sin supervisor: solo lectura» o «Sin supervisor: bloqueada por política»)».

## 5. Cobertura de referencias visuales: escasa

Comprobado: `imports/` está vacío; no hay `mockups/` ni `wireframes/`; DESIGN enlaza `.working/direction-consola.html` y ambos documentos dicen que mandan sobre la maqueta. `.working/` no está en `.gitignore`, así que el enlace se publicará.

### Hallazgos
- **menor** El memlog (línea 7) preveía 1 o 2 maquetas (Bandeja y quizá Sesión), y solo existe la dirección elegida, que en la práctica es la maqueta de la Bandeja (ya incluye «Resueltas» y el interlineado 1,55); los documentos no dicen qué ilustra, y la variante `direction-consola-oscuro.html` no está enlazada (DESIGN §Brand & Style). *Arreglo:* «Maqueta de la Bandeja en claro y oscuro: [claro](…), [oscuro](…). No hay maqueta de la Sesión».

## 6. Exceso y sobreespecificación: fuerte

Sin hallazgos que merezcan cambio. Los recorridos repiten el PRD lo justo para fijar textos y momentos; «Resueltas» se explica dos veces (Component Patterns y State Patterns), lo que es tolerable.

## 7. Disciplina de herencia: adecuada

Comprobado: `sources` resuelven (PRD y anexo); nombres de UJ literales; rutas y decisiones idénticas al memlog; referencias de EXPERIENCE a tokens de DESIGN resuelven; nombres de componentes iguales en las dos.

### Hallazgos
- **importante** Título de la pestaña contradictorio: Notificaciones fija «(2) Bandeja · Holdpoint» y dice que se ve «desde cualquier pantalla», mientras Accessibility Floor exige que «el título de la pestaña nombra la pantalla» (EXPERIENCE §Notificaciones punto 1; §Accessibility Floor; UJ-2 paso 2). *Arreglo:* formato único «({n}) {Pantalla} · Holdpoint», con «(n)» solo para quien tiene el rol de responsable y n > 0.
- **menor** EXPERIENCE dice que FR-2 «solo se las da al auditor; el PRD se actualiza aparte», y la tabla de roles repite «amplía FR-2»; el PRD ya recoge que el responsable consulta las sesiones (EXPERIENCE §Information Architecture; §Roles y permisos). *Arreglo:* sustituir por «Según FR-2, el responsable consulta las sesiones para tener contexto» y quitar «(amplía FR-2)».
- **menor** «Petición» no es término del glosario (el término es «llamada retenida») y EXPERIENCE prohíbe sinónimos, pero da nombre a `fila-peticion`, `cuerpo-peticion`, `peticion-relleno` y «Fila de petición». No llega a textos visibles (DESIGN y EXPERIENCE, passim). *Arreglo:* renombrar a `fila-llamada`, `cuerpo-llamada`, etc., o declarar una vez que «petición» es solo nombre interno de componente.

## 8. Encaje de forma: fuerte

DESIGN sigue el orden canónico (Brand & Style → Colors → Typography → Layout & Spacing → Elevation & Depth → Shapes → Components → Do's and Don'ts). EXPERIENCE tiene todos los apartados por defecto; los inventados (Notificaciones, Roles y permisos en la UI, Preguntas abiertas) se ganan el sitio. Responsive no hace falta (una superficie, resuelta en Foundation).

### Hallazgos
- **menor** Falta Inspiración, que aplica porque el memlog registra dos direcciones descartadas (Sereno y Torre) y DESIGN cita Grafana y Linear (memlog líneas 16 y 21; DESIGN §Brand & Style). *Arreglo:* una frase en Brand & Style: «Se descartaron Sereno y Torre (en `.working/`) por ser menos densas».

## Notas mecánicas

- Frontmatter: DESIGN lleva `name` y `description` (obligatorios por la especificación) y además `title`, `status`, `created`, `updated` y `sources`, que la especificación no prevé pero no estorban.
- Los tokens de `components` solo citan la variante clara; la regla de usar la pareja `-oscuro` está en §Colors y en Do's and Don'ts. Suficiente.
- Anclas: `DESIGN.md#colors`, `DESIGN.md#components`, `EXPERIENCE.md#component-patterns`, `#notificaciones` y `prd.md#3-glosario` existen; `prd.md#23-recorridos-clave` depende del generador de anclas («2.3» → `23`), correcto en GitHub.
- Sin diagramas Mermaid.
- Las marcas `[ASSUMPTION]` (textos de error al agente, «Sin permiso» y confirmación en línea) están bien localizadas y enlazadas a las preguntas abiertas.
