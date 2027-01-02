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

Navegación lateral (Bandeja, Servidores, Sesiones, Ajustes) con el usuario, sus roles y «Salir» abajo. El usuario se muestra por su nombre visible (`displayName`, que viene de la configuración; por ejemplo «Lucía»), y los roles, sin género: «Administración», «Responsable», «Auditoría», separados por « · ». Sin haber entrado, toda ruta lleva a `/login`, y tras entrar se vuelve a la ruta pedida (incluido `?call={id}`) si el rol la permite. Lo mismo si la sesión del panel caduca a mitad de uso (`401`): lleva a `/login` y, al entrar, vuelve a la ruta en la que estaba.

| Pantalla | Ruta | Rol | Contenido | FR |
| --- | --- | --- | --- | --- |
| Entrar ([maqueta](mockups/key-login.html)) | `/login` | Ninguno | Usuario, contraseña y error | FR-1 |
| Bandeja ([maqueta](mockups/key-inbox.html)) | `/inbox`, `/inbox?call={id}` | Responsable | Peticiones pendientes y «Resueltas» | FR-13 a FR-19, FR-21 |
| Servidores ([maqueta](mockups/key-servers.html)) | `/servers` | Administrador | Nombre, URL, número de herramientas y «Última lectura» (`toolsReadAt`); «Registrar servidor». La credencial no aparece en la lista | FR-3 |
| Alta de servidor ([maqueta](mockups/key-servers.html)) | `/servers/new` | Administrador | Formulario de alta, en un diálogo sobre Servidores | FR-3 |
| Servidor ([maqueta](mockups/key-server.html)) | `/servers/{id}` | Administrador | URL, número de herramientas activas, «Última lectura» (`toolsReadAt`) y «Credencial guardada» o «Sin credencial». Herramientas con descripción, clasificación y política; «Volver a leer herramientas» | FR-4 a FR-8 |
| Sesiones ([maqueta](mockups/key-sessions.html)) | `/sessions` | Auditor o responsable | Agente, último objetivo, inicio, número de llamadas, porcentaje de llamadas retenidas y la etiqueta «En curso» si sigue activa; primero la de actividad más reciente | FR-10, FR-22 |
| Sesión ([maqueta](mockups/key-session.html)) | `/sessions/{id}` | Auditor o responsable | Resumen (con «En curso» si sigue activa) y línea de tiempo | FR-9, FR-12, FR-21, FR-23 |
| Ajustes ([maqueta](mockups/key-settings.html)) | `/settings` | Administrador | Espera máxima | FR-16 |

**Pantalla inicial:** responsable → Bandeja; administrador → Servidores; auditor → Sesiones. Con varios roles manda el orden responsable > administrador > auditor: Lucía (administradora y responsable) empieza en la Bandeja.

Según FR-2, el responsable puede consultar las sesiones para tener contexto. El tiempo máximo del supervisor (FR-19) se configura solo en el despliegue. FR-11 y FR-20 no tienen pantalla: se ven por su efecto en la Bandeja y la Sesión, o son configuración.

## Voice and Tone

Microcopia en español, sin exclamaciones. Los textos viven en un fichero separado del código, con una clave por texto (NFR-5). Las rutas van en inglés.

**Petición** es el nombre del componente que muestra una llamada retenida en la Bandeja; los textos de la interfaz dicen «llamada», y el resto de términos se usan tal cual el glosario.

| Hacer | No hacer |
| --- | --- |
| «3 llamadas esperando · caducan a los 5 min» | «¡Tienes 3 solicitudes nuevas!» |
| «No hay llamadas esperando. Las nuevas aparecerán aquí sin recargar.» | «Bandeja vacía» |
| «Rechazada por Lucía: no está duplicada, es de otro navegador» | «Operación denegada» |
| «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.» | «Error 500» |
| «✔ Guardado» junto al control | Un aviso emergente por cada cambio |
| Veredicto, permiso de sesión, espera máxima | «Ticket», «timeout», «solicitud» |

**Errores que recibe el agente (FR-12), tal como se ven en la Sesión.** Los textos están fijados en [docs/api.md](../../../../docs/api.md#errores-al-agente-fr-12); el panel muestra el mismo.

| Motivo | Texto en el panel |
| --- | --- |
| Bloqueada por política | «Bloqueada por política: la herramienta {herramienta} está bloqueada.» |
| Rechazada con motivo | «Rechazada por {usuario}: {motivo}» |
| Rechazada sin motivo | «Rechazada por {usuario}: un responsable rechazó la llamada.» |
| Caducada | «Caducada: nadie decidió en {espera máxima}.» |
| Servidor no disponible | «Servidor no disponible: no se pudo llegar a {servidor}.» |
| Error HTTP del servidor | «Error del servidor: {servidor} respondió con HTTP {código}.» |

Todos llevan la marca «Error para el agente»: el agente lo recibió como error, no como resultado. `{usuario}` es el nombre visible (`displayName`) y `{espera máxima}` se escribe en minutos con el formato «5 min». La Sesión no compone estos textos: muestra tal cual el `message` del evento `ErrorReturned`, que ya los trae.

**Errores del panel.** El panel traduce por el número de `ErrorCode` ([docs/api.md](../../../../docs/api.md#códigos-de-error)); nunca muestra el `codeDesc` ni el código HTTP.

| `code` | `codeDesc` | Dónde se ve | Texto |
| --- | --- | --- | --- |
| 1 | `invalid_credentials` | Entrar | «Usuario o contraseña incorrectos.» |
| 2 | `server_unreachable` | Alta y relectura | Alta: «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.» Relectura: «No se pudo conectar con el servidor: {motivo}. No se ha cambiado nada.» |
| 3 | `not_an_mcp_server` | Alta y relectura | «El servidor respondió, pero no como servidor MCP: {motivo}. No se ha guardado nada.» (en la relectura, «No se ha cambiado nada.») |
| 4 | `server_name_taken` | Alta, junto al nombre | «Ya hay un servidor con ese nombre.» |
| 5 | `tool_conflict` | Alta y relectura | «El servidor ofrece una herramienta con un nombre que ya está en uso en la pasarela. No se ha guardado nada.» (en la relectura, «No se ha cambiado nada.») |
| 6 | `server_not_found` | Servidor | «No existe este servidor», con enlace a la lista |
| 7 | `tool_not_found` | Servidor, junto al selector | «Esta herramienta ya no existe. Vuelve a leer las herramientas.»; el selector vuelve al valor anterior |
| 8 | `call_not_found` | Bandeja con `?call={id}` | «Esa llamada no existe.» |
| 9 | `session_not_found` | Sesión | «No existe esta sesión», con enlace a la lista |
| 10 | `max_wait_out_of_range` | Ajustes | «Escribe un número de 1 a 30.» |
| 11 | `already_resolved` | Bandeja | Según el estado real: ver [State Patterns](#state-patterns) |
| 12 | `forbidden` | Ruta de otro rol o acción | «No tienes permiso para ver esta pantalla.» (o, en una acción, «No tienes permiso para hacer esto.») |
| 13 | `unauthenticated` | Cualquier pantalla | Sin texto: lleva a `/login` y, al entrar, vuelve a la ruta en la que estaba |
| 19 | `invalid_request` | Formularios y acciones | «No se pudo guardar: faltan datos o no son válidos.» |
| 20 | `gateway_unavailable` | Alta y relectura | «No se pudo llegar a la pasarela. No se ha guardado nada.» (en la relectura, «No se ha cambiado nada.») |
| 22 | `server_credential_rejected` | Alta y relectura | «El servidor no aceptó la credencial. No se ha guardado nada.» o, si no se indicó ninguna, «El servidor pide una credencial. No se ha guardado nada.» (en la relectura, según el servidor tenga o no credencial, y con «No se ha cambiado nada.») |
| — | Sin `code` o sin respuesta (500, 502, fallo de red) | Cualquier pantalla o acción | «No se pudo completar. Inténtalo de nuevo.» Es también el motivo de «Error al cargar» |

`{motivo}` sale de `ConnectionFailureReason`:

| `reason` | `reasonDesc` | `{motivo}` |
| --- | --- | --- |
| 1 | `timeout` | «tiempo de espera agotado tras 10 s» |
| 2 | `connection_refused` | «el servidor rechazó la conexión» |
| 3 | `dns_failure` | «no se encuentra el nombre del servidor» |
| 4 | `tls_failure` | «falló el certificado o la conexión segura» |
| 5 | `http_error` | «el servidor respondió con un error HTTP» |
| 6 | `protocol` | «la respuesta no sigue el protocolo MCP» |
| 7 | `other` | «error inesperado» |
| 8 | `unsupported_version` | «no hay una versión de MCP común» |

## Component Patterns

Comportamiento; la anatomía visual está en [DESIGN.md](DESIGN.md#components). Composición de referencia: [Bandeja](mockups/key-inbox.html), [Sesión](mockups/key-session.html), [Servidores y alta](mockups/key-servers.html), [Servidor](mockups/key-server.html) y [Ajustes](mockups/key-settings.html).

| Componente | Dónde | Reglas |
| --- | --- | --- |
| Petición | Bandeja | Agente, sesión (enlace a `/sessions/{id}`), el objetivo con el que se evaluó la llamada o «Sin objetivo declarado», herramienta, servidor, argumentos con los sensibles como `••••••` (FR-21), política (con la marca «Permiso de sesión» si `sessionGrantApplied`: entonces la retuvo el supervisor), veredicto y tiempo restante en `m:ss`, que baja cada segundo. Orden: la que caduca antes, primero. Con 60 s o menos pasa a urgente, sea cual sea la espera máxima. Al resolverse pasa a «Resueltas» con su estado, quién decidió y cuándo, como «hace {n} min»; en «Resueltas», la última resuelta va primero. «Aprobar para toda la sesión» solo aparece si la petición tiene objetivo: en la sesión sin objetivo el veredicto nunca es «encaja» y el permiso no dejaría pasar nada. La de `?call={id}` se desplaza a la vista, recibe el foco y queda resaltada con «Desde el aviso» hasta que se resuelve o se sale de la Bandeja. |
| Selectores de política y clasificación | Servidor | Uno por herramienta. Se guarda al cambiarlo, sin botón global, con «✔ Guardado» unos segundos. Si falla, vuelve al valor anterior con el error al lado; el de la política solo se ve mientras siga activa la política que había al fallar. Si un guardado da error pero sí se hizo, cuando el servidor lo trae se quita el error y sale «✔ Guardado». Junto a la política, la marca «Propuesta» (FR-7) o, si el administrador la cambió, «Manual». La clasificación corregida lleva la marca «Manual» bajo su selector, junto al aviso; la derivada no lleva ninguna. Al cambiar la clasificación, la política se recalcula solo si sigue siendo «Propuesta» (FR-8). En el MVP, una política o una clasificación manual no vuelve a la propuesta: no hay opción para quitarla. Si una acción del usuario recalcula la política propuesta, bajo su selector sale «Recalculada: {política}» hasta el siguiente cambio en la herramienta, la siguiente relectura que se pida después de él o salir de la pantalla (no sale mientras haya un cambio de política pendiente), y una región invisible anuncia «Política recalculada: {política}», o «{n} políticas recalculadas. Están marcadas en la tabla.». Los cambios de otros administradores no se avisan. |
| Línea de tiempo | Sesión | Orden cronológico. El objetivo declarado y cada cambio de objetivo (FR-9) se intercalan en el momento en que ocurren; entre ellos, un grupo por llamada con hasta cuatro etiquetas (**Política**, **Veredicto**, **Decisión**, **Resultado**) según cómo acabó: ver [Finales de llamada](#finales-de-llamada-en-la-línea-de-tiempo). Cada llamada muestra el objetivo con el que se evaluó; el resumen, el último. Argumentos y respuesta, plegados y desplegables uno a uno. Arriba, el resumen en pares etiqueta/valor: agente, último objetivo, inicio, número de llamadas y porcentaje de llamadas retenidas con «n de m llamadas retenidas», y la etiqueta «En curso» si la sesión sigue activa. |
| Alta de servidor | Alta de servidor | Diálogo modal sobre la lista, con el foco en «Nombre». Nombre, URL y credencial opcional (campo de contraseña), con 100, 2048 y 4096 caracteres como máximo. Bajo la credencial, «Opcional. Déjala vacía si el servidor no la pide.»; tras un fallo que la llevaba, «La credencial se ha borrado. Escríbela de nuevo si el servidor la pide.». «Registrar» se activa con el nombre y la URL rellenos y muestra «Conectando…» mientras la pasarela prueba. Si va bien, lleva al servidor. Si falla, muestra el motivo, conserva lo escrito salvo la credencial y no guarda nada (FR-3). Después, la credencial nunca se muestra: solo «Credencial guardada» o «Sin credencial». |
| Volver a leer herramientas | Servidor | Relee las herramientas (FR-5) y resume «{n} nuevas, {n} retiradas, {n} cambiadas», nombrando solo las partes que no son cero (por ejemplo «2 nuevas, 1 retirada»); las cambiadas son las que cambiaron de clasificación derivada. Si no cambia nada: «Sin cambios». El resumen sale en un diálogo, «Herramientas leídas», con «Cerrar» (con el foco; `Esc` hace lo mismo); al cerrarlo, el foco vuelve a «Volver a leer herramientas». Un clic fuera no lo cierra. Si falla, no hay diálogo: el error sale en la página. Las filas cuya política propuesta cambia por la relectura muestran «Recalculada: {política}», y se anuncian al cerrar el diálogo. Si la relectura da error pero sí se aplicó, también salen, y se anuncian al llegar el servidor. Las nuevas llegan con su política propuesta; las retiradas salen de la tabla y se conservan para las sesiones pasadas. Una herramienta retirada que reaparece vuelve con sus ajustes (clasificación y política). |
| Espera máxima | Ajustes | Campo numérico en minutos, de 1 a 30 (5 por defecto), con «Guardar». Fuera de rango: «Escribe un número de 1 a 30.». Se aplica a las llamadas que se retengan después; las pendientes conservan su plazo. |
| Indicador de conexión | Cabecera de la Bandeja | «● En vivo» con la conexión en tiempo real; «● Reconectando» al perderla. |
| Contador de pendientes | Título y navegación | Ver [Notificaciones](#notificaciones). |

### Finales de llamada en la línea de tiempo

Qué etiquetas lleva cada llamada de la Sesión. «—» significa que la etiqueta no aparece. La Política es la que se aplicó («permitir», «pedir aprobación» o «bloquear»); el Veredicto, la insignia con su explicación. Las horas van en `hh:mm`.

| Final | Política | Veredicto | Decisión | Resultado |
| --- | --- | --- | --- | --- |
| Permitida sin retener | permitir | «✔ Encaja» y explicación | — | Respuesta |
| Solo lectura | permitir | «Sin supervisor: solo lectura» | — | Respuesta |
| Bloqueada por política | bloquear | «Sin supervisor: bloqueada por política» | — | «Error para el agente» y «Bloqueada por política: la herramienta {herramienta} está bloqueada.» |
| Tratada como permitida por un permiso de sesión | pedir aprobación, con la marca «Permiso de sesión» | «✔ Encaja» y explicación | — | Respuesta |
| Retenida y aprobada | La aplicada | El que tenía | Primera línea: «Retenida por la política» (la política pedía aprobación) o «Retenida por el supervisor» (la política permitía y el veredicto no fue «Encaja»). Después: «✔ Aprobada por {usuario} · {hora}» y, si se concedió, «· para toda la sesión» | Respuesta |
| Aprobada y bloqueada antes de reenviar | La aplicada en la retención; después, «bloquear» | El que tenía | «Retenida por…» y «✔ Aprobada por {usuario} · {hora}» | «Error para el agente» y «Bloqueada por política: la herramienta {herramienta} está bloqueada.» |
| Retenida y rechazada | La aplicada | El que tenía | «Retenida por…» y «✖ Rechazada por {usuario} · {hora}» | «Error para el agente» y «Rechazada por {usuario}: {motivo}» o el genérico sin motivo |
| Caducada | La aplicada | El que tenía | «Retenida por…» y «⏱ Caducada · {hora}» | «Error para el agente» y «Caducada: nadie decidió en {espera máxima}.» |
| Cancelada por el agente | La aplicada | El que tenía | «Retenida por…» y «⊘ Cancelada por el agente · {hora}» | — (el agente ya no espera) |
| No entregada | La aplicada | El que tenía | La que hubo, si la hubo | «No entregada: el agente ya no esperaba» |
| Servidor no disponible | La aplicada | El que tenía | La que hubo, si la hubo | «Error para el agente» y «Servidor no disponible: no se pudo llegar a {servidor}.» |
| Error marcado por el propio servidor (`isError`) | La aplicada | El que tenía | La que hubo, si la hubo | «Error del servidor» y su contenido, plegable como la respuesta |
| En curso (sesión «En curso») | La aplicada | El que tenía | Si está retenida: «Retenida por…» y «Pendiente», en el color de pendiente | «Esperando respuesta» mientras la herramienta no ha respondido |

Si la política pedía aprobación sin permiso de sesión y además el veredicto no fue «Encaja», manda «Retenida por la política». Con permiso de sesión, una llamada retenida lo es siempre por el supervisor: «Retenida por el supervisor» (lo dice `sessionGrantApplied` del evento `PolicyApplied`). Un veredicto «? No disponible» lleva su explicación (ver [State Patterns](#state-patterns)).

## State Patterns

| Estado | Dónde | Tratamiento |
| --- | --- | --- |
| Vacío | Bandeja | «No hay llamadas esperando. Las nuevas aparecerán aquí sin recargar.» |
| Vacío | Servidores | «Todavía no hay servidores. Registra el primero.» y «Registrar servidor». |
| Vacío | Servidor | «Este servidor no ofrece herramientas.», en lugar de la tabla. |
| Vacío | Sesiones | «Todavía no hay sesiones. Aparecerán cuando un agente use la pasarela.» (La sesión la abre el agente al declarar su objetivo o con su primera llamada: [arquitectura, AD-6](../../architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-6--sesión-con-identificador-emitido-por-la-gateway-transporte-sin-estado).) |
| Cargando | Todas | Filas esqueleto con la forma de la lista. |
| Error al cargar | Todas | Motivo y «Reintentar» en la zona de contenido; la navegación sigue disponible. |
| No existe | Servidor, Sesión | «No existe este servidor» o «No existe esta sesión», con enlace a la lista. |
| Credenciales incorrectas | Entrar | «Usuario o contraseña incorrectos.», sin decir cuál falla (FR-1). La contraseña se vacía; el usuario se conserva. |
| Sesión del panel caducada (`401`) | Todas | Lleva a `/login` y, al entrar, vuelve a la ruta en la que estaba. |
| Llamada inexistente en `?call={id}` | Bandeja | La Bandeja normal, con «Esa llamada no existe.» encima de las pendientes. |
| Fallo al volver a leer | Servidor | Mensaje con el motivo, como en el alta; no cambia nada. |
| Resueltas | Bandeja | Bajo las pendientes, en gris: las resueltas de los últimos 10 minutos con su estado y quién decidió, y siempre la de `?call={id}`, aunque esté resuelta. Si se aprobó para toda la sesión, lo dice: «✔ Aprobada para la sesión». «Sale de la bandeja» (FR-16) se lee como que sale de las pendientes. |
| Cuenta atrás en 0:00 | Bandeja | La petición muestra «Caducando…» en lugar del tiempo y espera el aviso de caducada o la siguiente recarga. Las acciones siguen activas: la API decide. |
| Ya no está pendiente al decidir (`409 already_resolved`, FR-14) | Bandeja | La acción no se aplica; la petición se muestra según el estado real que devuelve la API. Con `decidedBy` (aprobada o rechazada): pasa a «Resueltas» con «Ya la resolvió {usuario}: {aprobada o rechazada}». Caducada o cancelada: pasa a «Resueltas» con «Ya no está pendiente: {caducada o cancelada por el agente}». Si la API la devuelve aún `Pending`: «Caducando…», como en 0:00. |
| Caducada (FR-16) | Bandeja | Pasa a «Resueltas» como «⏱ Caducada». |
| Cancelada por el agente (FR-17) | Bandeja | Pasa a «Resueltas» como «⊘ Cancelada por el agente»; ya no se puede aprobar. |
| Deja de estar pendiente con el motivo o la confirmación abiertos | Bandeja | Se cierran y lo escrito se descarta; la petición pasa a «Resueltas» con su estado y `aria-live` lo anuncia. El foco va a la siguiente pendiente o, si no queda ninguna, al encabezado de la Bandeja. |
| Conexión en tiempo real perdida | Bandeja | «● Reconectando» y la banda «Sin conexión en tiempo real. Reintentando…». Las acciones siguen activas y la API decide; si falla, el error sale en la petición. Al reconectar se recarga la lista sin perder la posición. En otras pantallas el contador puede quedar desfasado hasta reconectar. |
| Sesión en curso | Sesiones, Sesión | Etiqueta «En curso» junto al objetivo (Sesiones) y en el resumen (Sesión); en la Sesión, los eventos nuevos se añaden al final sin recargar. |
| Sesión sin objetivo | Bandeja, Sesiones, Sesión | «Sin objetivo declarado», una por agente. Veredicto «? No disponible» con la explicación «Sin objetivo declarado», sin llamar al supervisor (arquitectura, AD-8). |
| Veredicto no disponible | Bandeja, Sesión | «? No disponible» con una de tres explicaciones: «Sin objetivo declarado», «El supervisor no respondió a tiempo.» (tiempo agotado) o «El supervisor falló al evaluar la llamada.». |
| Porcentaje de retenidas sin llamadas | Sesiones, Sesión | «0 %» y «0 de 0 llamadas retenidas». El porcentaje se redondea a entero. |
| Guardado | Ajustes | Tras «Guardar», «✔ Guardado» junto al botón unos segundos. |
| Cancelar el alta | Alta de servidor | «Cancelar», `Esc` o «Atrás» cierran el diálogo sin guardar nada, el foco vuelve a «Registrar servidor» y la lista se recarga. Un clic fuera no lo cierra. |
| Salir mientras conecta | Alta de servidor | Al pulsar «Cancelar», `Esc` o «Atrás», un segundo diálogo encima: «¿Salir del alta?», «Se interrumpirá el intento de conexión con el servidor.», con «Seguir esperando» (con el foco; `Esc` hace lo mismo) e «Interrumpir y salir». Si llega la respuesta, se cierra solo. Si la sesión caduca, se va a Entrar sin preguntar. |
| Campo demasiado largo | Alta de servidor | «Máximo {n} caracteres.» bajo el campo, y «Registrar» desactivado. |
| URL sin `http://` o `https://` | Alta de servidor | Al pulsar «Registrar», «Escribe una URL que empiece por http:// o https://.» bajo el campo URL, con el foco en él. No se envía nada y la credencial se conserva. El aviso desaparece al cambiar la URL. |
| Avisos del navegador | Bandeja | «Activar avisos» solo aparece mientras el navegador no tiene permiso de notificaciones (ni concedido ni denegado). |
| Sin permiso | Ruta de otro rol | No aparece en la navegación. Con la URL escrita: «No tienes permiso para ver esta pantalla.» y enlace a la pantalla inicial del rol. |

## Interaction Primitives

- **Aprobar:** un clic, sin confirmación.
- **Rechazar:** abre en la petición «Motivo del rechazo (opcional)», de 500 caracteres como máximo, con «Confirmar rechazo» y «Cancelar»; `Intro` confirma y `Esc` cancela. Sin motivo, el agente recibe el genérico (FR-14).
- **Aprobar para toda la sesión:** solo en las peticiones con objetivo. Confirmación en la propia petición: «La herramienta {herramienta} quedará permitida el resto de esta sesión. El supervisor seguirá revisando cada llamada.», con «Aprobar para la sesión» y «Cancelar» (FR-15). En la Bandeja no hay diálogos; los únicos del MVP son el alta de servidor, el de [salir de ella mientras conecta](#state-patterns) y el del resultado de volver a leer las herramientas.
- **Sin deshacer:** una decisión es definitiva.
- **Teclado:** todo se hace con el teclado, con el orden de tabulación de la lectura. Sin atajos propios.

## Notificaciones

Tres avisos de llamada retenida nueva, que se suman:

1. **Título de la pestaña:** «({n}) {Pantalla} · Holdpoint» en todas las pantallas, con `n` pendientes si el usuario tiene el rol de responsable; sin pendientes, «{Pantalla} · Holdpoint». `{Pantalla}` es el nombre de la columna «Pantalla» de la tabla de pantallas (por ejemplo «Alta de servidor»), que es también su `h1`, salvo en el alta de servidor, donde el `h1` es el de la lista de debajo. El número sale de `GET /api/calls?status=1` al entrar en el panel y se actualiza con los avisos.
2. **Insignia** con el mismo número junto a «Bandeja».
3. **Notificación del navegador** (Notification API) por cada llamada retenida nueva: título «Llamada retenida: {herramienta}» y cuerpo «{agente} · {veredicto}», con `tag` = id de la llamada para que varias pestañas no la repitan.
   - **Permiso:** nunca por sorpresa. En la Bandeja, el responsable ve «Activar avisos» y el navegador pregunta solo al pulsarlo. Si lo deniega, queda «Avisos del navegador desactivados» y siguen el título y la insignia.
   - **Al pulsarla:** el navegador pasa a la pestaña del panel ya abierta (no abre otra) y navega a `/inbox?call={id}`.
   - **Límite:** solo con alguna pestaña del panel abierta; sin push ni service worker. Sin sonido.

## Accessibility Floor

- WCAG 2.2 AA; contraste comprobado en [DESIGN.md](DESIGN.md#colors).
- Veredicto, urgencia y estado se distinguen sin color: siempre icono y texto.
- Una región `aria-live="polite"` anuncia cada petición nueva («Nueva llamada retenida: {herramienta}, {veredicto}»), el paso a urgente y la salida de las pendientes. La cuenta atrás no se anuncia cada segundo.
- Foco visible en todo control (`{components.foco}`). Al abrir el motivo o la confirmación, el foco va a ellos; al cerrarlos, vuelve al botón que los abrió.
- Argumentos y respuesta plegables con `aria-expanded`; los ocultos se leen como «oculto».
- Cada selector se etiqueta con su herramienta («Política de delete_task»), y «Guardado» se anuncia, igual que la política recalculada («Política recalculada: {política}»).
- Un `h1` por pantalla.

## Key Flows

Recorridos completos en el [PRD, §2.3](../../prds/prd-holdpoint-2026-11-26/prd.md#23-recorridos-clave). Ajustes no tiene recorrido propio: hueco aceptado.

### UJ-1. Lucía pone el gestor de tareas detrás de la pasarela

1. Lucía entra y llega a la Bandeja; va a Servidores y pulsa «Registrar servidor».
2. Escribe nombre, URL y, si el servidor la pide, credencial, y pulsa «Registrar»; ve «Conectando…».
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

Solo se desactiva por estado: «Registrar» mientras conecta o con campos vacíos o demasiado largos, y las acciones de una petición mientras se envía la decisión.

## Preguntas abiertas

1. **Para la arquitectura: texto exacto de los errores al agente (FR-12).** El panel debe mostrar el mismo. **Resuelto:** los textos están en [docs/api.md](../../../../docs/api.md#errores-al-agente-fr-12).
2. **Para la arquitectura: veredicto en una sesión sin objetivo.** La maqueta enseña «? No disponible»; el PRD no lo fija. **Resuelto:** «No disponible», con la explicación «Sin objetivo declarado» (arquitectura, AD-8).
