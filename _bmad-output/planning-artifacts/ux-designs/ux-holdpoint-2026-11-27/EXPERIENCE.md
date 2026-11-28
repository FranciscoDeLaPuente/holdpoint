---
title: "EXPERIENCE: Holdpoint"
status: final
created: 2026-11-27
updated: 2026-11-28
sources:
  - ../../prds/prd-holdpoint-2026-11-26/prd.md
  - ../../prds/prd-holdpoint-2026-11-26/addendum.md
---

# Holdpoint: especificación de experiencia

Cubre solo el panel de las cinco historias del MVP (FR-1 a FR-23), con los términos del [glosario del PRD](../../prds/prd-holdpoint-2026-11-26/prd.md#3-glosario). Las maquetas de `mockups/` ilustran; si contradicen este documento o [DESIGN.md](DESIGN.md), mandan los documentos.

## Foundation

- **Plataforma:** web de escritorio, ancho mínimo útil de 1024 px. En móvil solo tiene que poder leerse.
- **Modos:** claro y oscuro, según `prefers-color-scheme`.
- **Librería de componentes:** ninguna. Componentes propios y reutilizables en tres capas, con catálogo en Storybook ([arquitectura, AD-23](../../architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-23--panel-por-componentes-reutilizables)).
- **Identidad visual:** [DESIGN.md](DESIGN.md), dirección «Consola». Este documento cubre el comportamiento.
- **Tiempo real:** la Bandeja, el contador y la Sesión en curso se actualizan sin recargar (FR-13). El mecanismo lo decide la arquitectura; además, la Bandeja abierta recarga sus pendientes cada 15 s por si se perdió un aviso (arquitectura, AD-2).

## Information Architecture

Navegación lateral (Bandeja, Servidores, Sesiones, Ajustes) con el usuario, sus roles y «Salir» abajo. Sin haber entrado, toda ruta lleva a `/login`, y tras entrar se vuelve a la ruta pedida (incluido `?call={id}`) si el rol la permite.

| Pantalla | Ruta | Rol | Contenido | FR |
| --- | --- | --- | --- | --- |
| Entrar ([maqueta](mockups/key-login.html)) | `/login` | Ninguno | Usuario, contraseña y error | FR-1 |
| Bandeja ([maqueta](mockups/key-inbox.html)) | `/inbox`, `/inbox?call={id}` | Responsable | Peticiones pendientes y «Resueltas» | FR-13 a FR-19, FR-21 |
| Servidores ([maqueta](mockups/key-servers.html)) | `/servers` | Administrador | Nombre, URL y número de herramientas; «Registrar servidor» | FR-3 |
| Alta de servidor ([maqueta](mockups/key-servers.html)) | `/servers/new` | Administrador | Formulario de alta | FR-3 |
| Servidor ([maqueta](mockups/key-server.html)) | `/servers/{id}` | Administrador | Herramientas con descripción, clasificación y política; «Volver a leer herramientas» | FR-4 a FR-8 |
| Sesiones ([maqueta](mockups/key-sessions.html)) | `/sessions` | Auditor o responsable | Agente, objetivo, inicio, número de llamadas y porcentaje de aprobación humana | FR-10, FR-22 |
| Sesión ([maqueta](mockups/key-session.html)) | `/sessions/{id}` | Auditor o responsable | Resumen y línea de tiempo | FR-9, FR-12, FR-21, FR-23 |
| Ajustes ([maqueta](mockups/key-settings.html)) | `/settings` | Administrador | Espera máxima | FR-16 |

**Pantalla inicial:** responsable → Bandeja; administrador → Servidores; auditor → Sesiones. Con varios roles manda el orden responsable > administrador > auditor: Lucía (administradora y responsable) empieza en la Bandeja.

Según FR-2, el responsable puede consultar las sesiones para tener contexto. El tiempo máximo del supervisor (FR-19) se configura solo en el despliegue. FR-11 y FR-20 no tienen pantalla: se ven por su efecto en la Bandeja y la Sesión, o son configuración.

## Voice and Tone

Microcopia en español, sin exclamaciones. Los textos viven en un fichero separado del código, con una clave por texto (NFR-5). Las rutas van en inglés.

**Petición** es el nombre visible de la llamada retenida en la interfaz; el resto de términos se usan tal cual el glosario.

| Hacer | No hacer |
| --- | --- |
| «3 llamadas esperando · caducan a los 5 min» | «¡Tienes 3 solicitudes nuevas!» |
| «No hay llamadas esperando. Las nuevas aparecerán aquí sin recargar.» | «Bandeja vacía» |
| «Rechazada por Lucía: no está duplicada, es de otro navegador» | «Operación denegada» |
| «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.» | «Error 500» |
| «✔ Guardado» junto al control | Un aviso emergente por cada cambio |
| Veredicto, permiso de sesión, espera máxima | «Ticket», «timeout», «solicitud» |

**Errores que recibe el agente (FR-12), tal como se ven en la Sesión** `[ASSUMPTION]` (el texto exacto lo fija la arquitectura):

| Motivo | Texto en el panel |
| --- | --- |
| Bloqueada por política | «Bloqueada por política: la herramienta {herramienta} está bloqueada.» |
| Rechazada con motivo | «Rechazada por {usuario}: {motivo}» |
| Rechazada sin motivo | «Rechazada por {usuario}: un responsable rechazó la llamada.» |
| Caducada | «Caducada: nadie decidió en {espera máxima}.» |
| Servidor no disponible | «Servidor no disponible: no se pudo llegar a {servidor}.» |

Todos llevan la marca «Error de herramienta»: el agente lo recibió como error, no como resultado.

## Component Patterns

Comportamiento; la anatomía visual está en [DESIGN.md](DESIGN.md#components). Composición de referencia: [Bandeja](mockups/key-inbox.html), [Sesión](mockups/key-session.html), [Servidores y alta](mockups/key-servers.html), [Servidor](mockups/key-server.html) y [Ajustes](mockups/key-settings.html).

| Componente | Dónde | Reglas |
| --- | --- | --- |
| Petición | Bandeja | Agente, sesión (enlace a `/sessions/{id}`), objetivo o «Sin objetivo declarado», herramienta, servidor, argumentos con los sensibles como `••••••` (FR-21), política, veredicto y tiempo restante en `m:ss`, que baja cada segundo. Orden: la que caduca antes, primero. Con 60 s o menos pasa a urgente, sea cual sea la espera máxima. Al resolverse pasa a «Resueltas» con su estado, quién decidió y cuándo. La de `?call={id}` se desplaza a la vista, recibe el foco y queda resaltada con «Desde el aviso» hasta que se resuelve o se sale de la Bandeja. |
| Selectores de política y clasificación | Servidor | Uno por herramienta. Se guarda al cambiarlo, sin botón global, con «✔ Guardado» unos segundos. Si falla, vuelve al valor anterior con el error al lado. Junto a la política, la marca «Propuesta» (FR-7) o, si el administrador la cambió, «Manual». Al cambiar la clasificación, la política se recalcula solo si sigue siendo «Propuesta» (FR-8). |
| Línea de tiempo | Sesión | Orden cronológico. Primero el objetivo declarado y sus cambios (FR-9); después, un grupo por llamada con cuatro etiquetas: **Política**; **Veredicto** (o «Sin supervisor: solo lectura» o «Sin supervisor: bloqueada por política»); **Decisión** (quién, cuándo, motivo, permiso de sesión); **Resultado** (respuesta o error que recibió el agente). Argumentos y respuesta, plegados y desplegables uno a uno. Arriba, el resumen en pares etiqueta/valor: agente, objetivo, inicio, número de llamadas y porcentaje de aprobación humana con «n de m llamadas retenidas». |
| Alta de servidor | Alta de servidor | Nombre, URL y credencial (campo de contraseña). «Registrar» se activa con los tres rellenos y muestra «Conectando…» mientras la pasarela prueba. Si va bien, lleva al servidor. Si falla, muestra el motivo, conserva lo escrito salvo la credencial y no guarda nada (FR-3). Después, la credencial nunca se muestra: solo «Credencial guardada». |
| Volver a leer herramientas | Servidor | Relee las herramientas (FR-5) y resume «2 nuevas, 1 retirada». Las nuevas llegan con su política propuesta; las retiradas salen de la tabla y siguen en el registro de eventos. |
| Espera máxima | Ajustes | Campo numérico en minutos, de 1 a 30 (5 por defecto), con «Guardar». Fuera de rango: «Escribe un número de 1 a 30.». Se aplica a las llamadas que se retengan después; las pendientes conservan su plazo. |
| Indicador de conexión | Cabecera de la Bandeja | «● En vivo» con la conexión en tiempo real; «● Reconectando» al perderla. |
| Contador de pendientes | Título y navegación | Ver [Notificaciones](#notificaciones). |

## State Patterns

| Estado | Dónde | Tratamiento |
| --- | --- | --- |
| Vacío | Bandeja | «No hay llamadas esperando. Las nuevas aparecerán aquí sin recargar.» |
| Vacío | Servidores | «Todavía no hay servidores. Registra el primero.» y «Registrar servidor». |
| Vacío | Sesiones | «Todavía no hay sesiones. Aparecerán cuando un agente use la pasarela.» (La sesión la abre el agente al declarar su objetivo o con su primera llamada: [arquitectura, AD-6](../../architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-6--sesión-con-identificador-emitido-por-la-gateway-transporte-sin-estado).) |
| Cargando | Todas | Filas esqueleto con la forma de la lista. |
| Error al cargar | Todas | Motivo y «Reintentar» en la zona de contenido; la navegación sigue disponible. |
| No existe | Servidor, Sesión | «No existe este servidor» o «No existe esta sesión», con enlace a la lista. |
| Credenciales incorrectas | Entrar | «Usuario o contraseña incorrectos.», sin decir cuál falla (FR-1). |
| Fallo al volver a leer | Servidor | Mensaje con el motivo, como en el alta; no cambia nada. |
| Resueltas | Bandeja | Bajo las pendientes, en gris: las resueltas de los últimos 10 minutos con su estado y quién decidió, y siempre la de `?call={id}`, aunque esté resuelta. «Sale de la bandeja» (FR-16) se lee como que sale de las pendientes. |
| Ya resuelta por otro (FR-14) | Bandeja | La acción no se aplica; la petición pasa a «Resueltas» con «Ya la resolvió {usuario}: {aprobada o rechazada}». |
| Caducada (FR-16) | Bandeja | Pasa a «Resueltas» como «⏱ Caducada». |
| Cancelada por el agente (FR-17) | Bandeja | Pasa a «Resueltas» como «⊘ Cancelada por el agente»; ya no se puede aprobar. |
| Deja de estar pendiente con el motivo o la confirmación abiertos | Bandeja | Se cierran y lo escrito se descarta; la petición pasa a «Resueltas» con su estado y `aria-live` lo anuncia. El foco va a la siguiente pendiente o, si no queda ninguna, al encabezado de la Bandeja. |
| Conexión en tiempo real perdida | Bandeja | «● Reconectando» y la banda «Sin conexión en tiempo real. Reintentando…». Las acciones siguen activas y la API decide; si falla, el error sale en la petición. Al reconectar se recarga la lista sin perder la posición. En otras pantallas el contador puede quedar desfasado hasta reconectar. |
| Sesión en curso | Sesión | Etiqueta «En curso»; los eventos nuevos se añaden al final sin recargar. |
| Sesión sin objetivo | Bandeja, Sesión | «Sin objetivo declarado». Veredicto «? No disponible» con la explicación «Sin objetivo declarado», sin llamar al supervisor (arquitectura, AD-8). |
| Sin permiso | Ruta de otro rol | No aparece en la navegación. Con la URL escrita: «No tienes permiso para ver esta pantalla.» y enlace a la pantalla inicial del rol `[ASSUMPTION]`. |

## Interaction Primitives

- **Aprobar:** un clic, sin confirmación.
- **Rechazar:** abre en la petición «Motivo del rechazo (opcional)» con «Confirmar rechazo» y «Cancelar»; `Intro` confirma y `Esc` cancela. Sin motivo, el agente recibe el genérico (FR-14).
- **Aprobar para toda la sesión:** confirmación en la propia petición: «La herramienta {herramienta} quedará permitida el resto de esta sesión. El supervisor seguirá revisando cada llamada.», con «Aprobar para la sesión» y «Cancelar» (FR-15). No hay diálogos en el MVP.
- **Sin deshacer:** una decisión es definitiva.
- **Teclado:** todo se hace con el teclado, con el orden de tabulación de la lectura. Sin atajos propios.

## Notificaciones

Tres avisos de llamada retenida nueva, que se suman:

1. **Título de la pestaña:** «({n}) {Pantalla} · Holdpoint» en todas las pantallas, con `n` pendientes si el usuario tiene el rol de responsable; sin pendientes, «{Pantalla} · Holdpoint».
2. **Insignia** con el mismo número junto a «Bandeja».
3. **Notificación del navegador** (Notification API) por cada llamada retenida nueva: título «Llamada retenida: {herramienta}» y cuerpo «{agente} · {veredicto}».
   - **Permiso:** nunca por sorpresa. En la Bandeja, el responsable ve «Activar avisos» y el navegador pregunta solo al pulsarlo. Si lo deniega, queda «Avisos del navegador desactivados» y siguen el título y la insignia.
   - **Al pulsarla:** el navegador pasa a la pestaña del panel ya abierta (no abre otra) y navega a `/inbox?call={id}`.
   - **Límite:** solo con alguna pestaña del panel abierta; sin push ni service worker. Sin sonido.

## Accessibility Floor

- WCAG 2.2 AA; contraste comprobado en [DESIGN.md](DESIGN.md#colors).
- Veredicto, urgencia y estado se distinguen sin color: siempre icono y texto.
- Una región `aria-live="polite"` anuncia cada petición nueva («Nueva llamada retenida: {herramienta}, {veredicto}»), el paso a urgente y la salida de las pendientes. La cuenta atrás no se anuncia cada segundo.
- Foco visible en todo control (`{components.foco}`). Al abrir el motivo o la confirmación, el foco va a ellos; al cerrarlos, vuelve al botón que los abrió.
- Argumentos y respuesta plegables con `aria-expanded`; los ocultos se leen como «oculto».
- Cada selector se etiqueta con su herramienta («Política de delete_task»), y «Guardado» se anuncia.
- Un `h1` por pantalla.

## Key Flows

Recorridos completos en el [PRD, §2.3](../../prds/prd-holdpoint-2026-11-26/prd.md#23-recorridos-clave). Ajustes no tiene recorrido propio: hueco aceptado.

### UJ-1. Lucía pone el gestor de tareas detrás de la pasarela

1. Lucía entra y llega a la Bandeja; va a Servidores y pulsa «Registrar servidor».
2. Escribe nombre, URL y credencial y pulsa «Registrar»; ve «Conectando…».
3. En `/servers/{id}` ve `list_tasks` de solo lectura con «permitir · Propuesta»; `delete_task`, destructiva con «pedir aprobación · Propuesta»; `edit_task`, sin anotar con «pedir aprobación · Propuesta».
4. **Momento culminante:** clasifica `edit_task` como normal; ve «✔ Guardado» y su política pasa sola a «permitir». Aceptar la propuesta es no tocar nada más.

Fallo: si el servidor no responde, el formulario muestra el motivo, conserva lo escrito salvo la credencial y no guarda nada.

### UJ-2. Lucía decide sobre un borrado mientras el agente espera

[Maqueta de la Bandeja](mockups/key-inbox.html) ([oscuro](mockups/key-inbox-oscuro.html)).

1. Lucía tiene el panel abierto en otra pestaña y los avisos activados.
2. El agente intenta `delete_task` y la llamada queda retenida. En menos de 2 s llega la notificación y la pestaña pasa a «(1) Bandeja · Holdpoint».
3. Pulsa la notificación y vuelve a la Bandeja con la petición resaltada «Desde el aviso»: argumentos, «✔ Encaja: borra una tarea marcada como duplicada» y 4:12 restantes. Si quiere contexto, abre la sesión desde la petición.
4. Ve que no es duplicada, pulsa «Rechazar» y escribe «no está duplicada, es de otro navegador».
5. **Momento culminante:** confirma; la petición pasa a «Resueltas» como rechazada y el contador desaparece del título. El agente recibe el motivo y sigue.

Fallo: si nadie decide en la espera máxima, la petición pasa a «⏱ Caducada» y el agente recibe el error de caducada.

### UJ-3. El supervisor para una llamada que la política dejaría pasar

1. En la misma sesión llega a la Bandeja `edit_task`, con «Política: permitir» y «✖ No encaja: cambiar la fecha de entrega no tiene que ver con limpiar duplicados».
2. **Momento culminante:** Lucía ve que la retuvo el supervisor y no la política, confirma que sobra y la rechaza sin motivo.

Fallo: si el supervisor no responde, la petición llega con «? No disponible» y se decide igual (FR-19).

### UJ-4. Jorge reconstruye la sesión

[Maqueta de la Sesión](mockups/key-session.html) ([oscuro](mockups/key-session-oscuro.html)).

1. Jorge (auditor) entra y llega a Sesiones; encuentra la de `claude-code-dev` por su objetivo, «Limpia las tareas duplicadas del proyecto».
2. En `/sessions/{id}`, el resumen da el agente, el inicio, las llamadas y «75 % · 3 de 4 llamadas retenidas».
3. Recorre la línea de tiempo: el objetivo, la búsqueda «Sin supervisor: solo lectura», los borrados con su decisión y la edición retenida por el supervisor.
4. **Momento culminante:** despliega los argumentos, ve el token como `••••••` y sabe, sin preguntar a nadie, qué hizo el agente, qué se decidió y quién lo decidió.

## Roles y permisos en la UI

Lo que un rol no puede usar no se muestra; nada se desactiva por rol (FR-2). La API rechaza igualmente toda operación sin el rol. Con varios roles, se suman.

| Elemento | Administrador | Responsable | Auditor |
| --- | --- | --- | --- |
| Bandeja, título con contador, insignia y notificaciones | Oculto | Visible, con acciones | Oculto |
| Servidores, Alta de servidor, Servidor y sus selectores | Visible, editable | Oculto | Oculto |
| Ajustes | Visible, editable | Oculto | Oculto |
| Sesiones y Sesión | Oculto | Solo lectura | Solo lectura |

Solo se desactiva por estado: «Registrar» mientras conecta o con campos vacíos, y las acciones de una petición mientras se envía la decisión.

## Preguntas abiertas

1. **Para la arquitectura: texto exacto de los errores al agente (FR-12).** El panel debe mostrar el mismo. **Resuelto:** los textos están en [docs/api.md](../../../../docs/api.md#errores-al-agente-fr-12).
2. **Para la arquitectura: veredicto en una sesión sin objetivo.** La maqueta enseña «? No disponible»; el PRD no lo fija. **Resuelto:** «No disponible», con la explicación «Sin objetivo declarado» (arquitectura, AD-8).
