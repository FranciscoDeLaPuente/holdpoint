## Índice

0. [Ficha del proyecto](#0-ficha-del-proyecto)
1. [Descripción general del producto](#1-descripción-general-del-producto)
2. [Arquitectura del sistema](#2-arquitectura-del-sistema)
3. [Modelo de datos](#3-modelo-de-datos)
4. [Especificación de la API](#4-especificación-de-la-api)
5. [Historias de usuario](#5-historias-de-usuario)
6. [Tickets de trabajo](#6-tickets-de-trabajo)
7. [Pull requests](#7-pull-requests)

---

## 0. Ficha del proyecto

### **0.1. Tu nombre completo:**

Francisco de la Puente González

### **0.2. Nombre del proyecto:**

**Holdpoint** — *where AI agents wait for clearance.*

### **0.3. Descripción breve del proyecto:**

Holdpoint es una torre de control para agentes de IA. Es una pasarela MCP que se pone entre los agentes (en el MVP, Claude Code) y los servidores MCP cuyas herramientas usan, y que decide sobre cada llamada: la deja pasar, la bloquea o la retiene hasta que una persona la apruebe desde un panel web en tiempo real. Antes, un supervisor con un LLM comprueba si la llamada encaja con el objetivo que el agente declaró al empezar. Todo queda registrado, con los argumentos sensibles ocultos, para poder reproducir la sesión. Es libre, de código abierto y ligero: arranca en local con Docker Compose y sin cuentas externas.

Los requisitos están en el [PRD](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md), que manda sobre el resto de los documentos.

### **0.4. URL del proyecto:**

No hay despliegue en la entrega 1, que es solo documentación. Tampoco se publicará en la nube después: el MVP se ejecuta en local con Docker Compose y no es un producto para producción ([PRD, §6](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#6-no-objetivos)). La evidencia de funcionamiento de la entrega final será un vídeo de la demo y el propio repositorio, con sus credenciales de prueba y los pasos de [1.4](#14-instrucciones-de-instalación).

### 0.5. URL o archivo comprimido del repositorio

- Repositorio (público): https://github.com/FranciscoDeLaPuente/holdpoint
- Seguimiento del trabajo: el [Project «Holdpoint»](https://github.com/users/FranciscoDeLaPuente/projects/2) y los [Issues](https://github.com/FranciscoDeLaPuente/holdpoint/issues), con los hitos Entrega 1, Entrega 2 y Entrega final.

---

## 1. Descripción general del producto

### **1.1. Objetivo:**

**El problema.** Hoy el control de un agente sobre sus herramientas MCP es todo o nada: si tiene conectado un servidor, puede llamar a cualquiera de sus herramientas, también a las destructivas. Los permisos de clientes como Claude Code los decide cada desarrollador en su máquina, el equipo no tiene una política común, no hay un registro compartido de qué hizo cada agente ni de quién lo autorizó, y los errores de criterio del agente (borrar lo que no debía) se descubren cuando ya están hechos.

**La solución.** Holdpoint convierte ese todo o nada en una decisión por llamada, con una persona en el bucle solo cuando hace falta:

1. **Solo la pasarela tiene las llaves.** Guarda las credenciales de los servidores MCP y es la única que llega a ellos, así que el agente no puede saltársela.
2. **Política por herramienta**, propuesta según el riesgo que declara cada una (las anotaciones `readOnlyHint` y `destructiveHint` de MCP) y ajustada por el administrador.
3. **Supervisor de intención**, que compara cada llamada que no es de solo lectura con el objetivo declarado de la sesión y la retiene si no encaja, aunque la política la permita.
4. **Aprobación en tiempo real** en un panel web, mientras el agente espera; si nadie decide a tiempo, la llamada caduca y el agente recibe un error que lo explica.
5. **Registro reproducible** de cada sesión, con los argumentos sensibles ocultos.

**Para quién.** Para equipos pequeños que ya trabajan con agentes de IA y quieren control sin perder agilidad. El PRD define cuatro usuarios (en un equipo pequeño, el administrador y el responsable suelen ser la misma persona, el tech lead):

| Usuario | Qué introduce | Qué le devuelve Holdpoint |
| --- | --- | --- |
| Administrador | Un servidor MCP (nombre, URL y credencial), la política y la clasificación de cada herramienta | Las herramientas del servidor con su riesgo y una política propuesta que solo tiene que revisar |
| Responsable | Su decisión sobre cada llamada retenida: aprobar, aprobar para toda la sesión o rechazar con un motivo | La llamada en tiempo real, con sus argumentos, el objetivo de la sesión y el veredicto del supervisor |
| Auditor | La sesión que quiere revisar | La sesión recorrida en orden: objetivo, llamadas, decisiones, quién decidió y qué devolvió la herramienta |
| Agente de IA | Su objetivo (`declare_goal`) y las llamadas a las herramientas | El resultado de la herramienta, o un error con el motivo (bloqueada, rechazada, caducada…) para ajustar su plan |

**Qué lo diferencia.** Por separado, ninguna pieza es nueva. Lo que no aparece junto en ninguna de las alternativas revisadas es la aprobación en un panel web en tiempo real dentro de un producto abierto, un supervisor que compara cada llamada con el objetivo declarado y la reproducción de la sesión, todo ello con un arranque ligero. Más detalle en el [brief de producto](_bmad-output/planning-artifacts/briefs/brief-holdpoint-2026-11-26/brief.md) y en la [comparación con las alternativas](_bmad-output/planning-artifacts/briefs/brief-holdpoint-2026-11-26/addendum.md#alternativas-revisadas). La idea de partida está en la [visión de producto](docs/vision/vision-producto.md).

### **1.2. Características y funcionalidades principales:**

El MVP tiene cinco historias imprescindibles, cada una de extremo a extremo (panel, API, pasarela y base de datos), con 23 requisitos funcionales ([PRD, §4](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#4-funcionalidades)):

| Historia | Qué hace | Requisitos |
| --- | --- | --- |
| Acceso y roles (base) | Entrar en el panel con usuarios de prueba fijos. Tres roles: administrador, responsable y auditor; un usuario con varios roles suma sus permisos | FR-1, FR-2 |
| 1. Registrar un servidor | Alta de un servidor MCP por URL y credencial. La pasarela se conecta, lee sus herramientas y las clasifica según sus anotaciones (solo lectura, normal, destructiva o sin anotar). Si algo falla, no se guarda nada a medias | FR-3 a FR-5 |
| 2. Políticas | Cada herramienta se permite, se bloquea o pide aprobación. Holdpoint propone la política según la clasificación, y el administrador la cambia o corrige la clasificación | FR-6 a FR-8 |
| 3. Aprobación en tiempo real | El agente declara su objetivo y la pasarela decide cada llamada. Las retenidas aparecen en la Bandeja sin recargar; el responsable aprueba (también para toda la sesión) o rechaza con un motivo. Caducan a los 5 minutos (configurable), y el agente puede abandonar la espera | FR-9 a FR-17 |
| 4. Supervisor de intención | Veredicto «encaja» o «no encaja» con una explicación breve, en modo simulado (determinista, para pruebas y demo) o con un modelo local de Ollama. Si falla, el veredicto es «no disponible» y la llamada queda retenida | FR-18 a FR-20 |
| 5. Reproducir una sesión | Registro de cada evento con los argumentos sensibles ocultos, lista de sesiones con su porcentaje de aprobación humana y línea de tiempo de cada sesión | FR-21 a FR-23 |

**La regla de decisión** es el corazón de la pasarela ([PRD, §4.5](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#45-decisión-sobre-cada-llamada)), y se aplica en este orden:

1. Si la política es **bloquear**, el agente recibe un error y la llamada no llega al servidor.
2. Si la herramienta es de **solo lectura** y su política es permitir, pasa directa, sin supervisor.
3. Cualquier otra llamada pasa por el **supervisor**.
4. Si la política es **permitir** (o hay permiso de sesión) y el veredicto es «encaja», pasa.
5. En cualquier otro caso, queda **retenida** hasta que una persona decida o caduque.

**Recorridos.** El PRD los cuenta con un servidor de ejemplo, un gestor de tareas: Lucía registra el servidor y revisa las políticas propuestas (UJ-1); un agente al que se le pide «limpia las tareas duplicadas» intenta borrar una tarea y Lucía rechaza el borrado desde el panel mientras el agente espera (UJ-2); el supervisor retiene un cambio de fecha que la política permitiría, porque no encaja con el objetivo (UJ-3); y Jorge, el auditor, reconstruye la sesión al día siguiente (UJ-4).

**Alcance.** Fuera del MVP quedan el transporte stdio, los recursos y prompts de MCP, OAuth y la gestión de usuarios, la separación por equipos, la nube y la alta disponibilidad, y la edición o baja de servidores. Las ideas que salieron durante la planificación sin entrar en el alcance están en las [líneas futuras](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#73-líneas-futuras): freno automático cuando un agente entra en bucle, hook de Claude Code, credenciales por usuario o torre local, entre otras. El reparto en épicas y el corte de la entrega 2 están en el [PRD, §7.1](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#71-dentro), y las métricas de éxito (SM-1 a SM-5), en el [§8](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#8-métricas-de-éxito).

### **1.3. Diseño y experiencia de usuario:**

Todavía no hay aplicación: las imágenes son capturas de las maquetas de la especificación de UX, en el orden del recorrido de la demo. El comportamiento de cada pantalla (estados, textos, accesibilidad y roles) está en [EXPERIENCE.md](_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/EXPERIENCE.md); la identidad visual (dirección «Consola», tokens de color, tipografía y componentes), en [DESIGN.md](_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/DESIGN.md); y las maquetas en HTML, en modo claro y oscuro, en [mockups/](_bmad-output/planning-artifacts/ux-designs/ux-holdpoint-2026-11-27/mockups/). Las capturas se regeneran desde las maquetas con `.claude/scripts/capturas-ux.py`.

El panel es una aplicación web de escritorio con navegación lateral (Bandeja, Servidores, Sesiones y Ajustes), que solo muestra lo que permite el rol del usuario. Al entrar, cada rol empieza en su pantalla: el responsable en la Bandeja, el administrador en Servidores y el auditor en Sesiones.

**1. Entrar.** Usuario y contraseña de prueba. Sin haber entrado, cualquier ruta lleva aquí, y al entrar se vuelve a la ruta pedida.

![Pantalla Entrar](docs/imagenes/ux/01-entrar.png)

**2. Servidores** (administrador). Los servidores registrados con su URL, el número de herramientas y la última lectura. La credencial nunca aparece.

![Pantalla Servidores](docs/imagenes/ux/02-servidores.png)

**3. Alta de servidor** (administrador). Nombre, URL y credencial. Si la pasarela no puede conectar, dice por qué y no guarda nada (UJ-1).

![Pantalla Alta de servidor](docs/imagenes/ux/03-alta-servidor.png)

**4. Servidor** (administrador). Las herramientas con su descripción, su clasificación y su política, marcadas como «Propuesta» o «Manual», y la acción «Volver a leer herramientas».

![Pantalla Servidor](docs/imagenes/ux/04-servidor.png)

**5. Bandeja** (responsable). Las llamadas retenidas llegan en tiempo real, con el agente, el objetivo, los argumentos, la política, el veredicto del supervisor y la cuenta atrás. Desde aquí se aprueba, se aprueba para toda la sesión o se rechaza con un motivo (UJ-2 y UJ-3).

![Pantalla Bandeja](docs/imagenes/ux/05-bandeja.png)

**6. Sesiones** (auditor o responsable). Cada sesión con su agente, su último objetivo, el número de llamadas y el porcentaje de aprobación humana; «En curso» si sigue activa.

![Pantalla Sesiones](docs/imagenes/ux/06-sesiones.png)

**7. Sesión** (auditor o responsable). El resumen y la línea de tiempo: cada objetivo declarado y cada llamada con su política, su veredicto, la decisión, quién la tomó y el resultado, con los argumentos sensibles ocultos (UJ-4).

![Pantalla Sesión](docs/imagenes/ux/07-sesion.png)

**8. Ajustes** (administrador). La espera máxima de las llamadas retenidas, de 5 minutos por defecto.

![Pantalla Ajustes](docs/imagenes/ux/08-ajustes.png)

### **1.4. Instrucciones de instalación:**

En la entrega 1 todavía no hay código: el repositorio contiene la documentación y el arnés de trabajo con IA. Esta sección tiene dos partes: cómo preparar el repositorio para trabajar en él, que ya vale hoy, y cómo se desplegará Holdpoint con Docker Compose a partir de la entrega 2, según la [arquitectura (Despliegue)](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#despliegue).

#### Preparar el repositorio

Después de clonarlo hay que preparar dos cosas.

**1. Activar los hooks de git.** Hacen cumplir las convenciones de ramas y commits, impiden los commits directos en `main` y buscan secretos antes de cada commit:

```sh
git config core.hooksPath .githooks
```

**2. Instalar gitleaks.** El hook `pre-commit` lo usa para rechazar cualquier commit con secretos ([arquitectura, AD-24](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-24--protección-de-secretos-en-el-repositorio-y-en-el-proceso)). Sin gitleaks, el hook no deja hacer commits. En Linux o WSL (x64), con la versión 8.30.1 y su checksum comprobado:

```sh
V=8.30.1
B=https://github.com/gitleaks/gitleaks/releases/download/v$V
curl -fsSLO "$B/gitleaks_${V}_linux_x64.tar.gz"
curl -fsSL -o gitleaks_checksums.txt "$B/gitleaks_${V}_checksums.txt"
grep " gitleaks_${V}_linux_x64.tar.gz$" gitleaks_checksums.txt | sha256sum -c -
tar -xzf "gitleaks_${V}_linux_x64.tar.gz" gitleaks
install -m 0755 gitleaks ~/.local/bin/gitleaks   # ~/.local/bin debe estar en el PATH
gitleaks version
```

En otros sistemas, la [página de releases de gitleaks](https://github.com/gitleaks/gitleaks/releases) tiene los binarios y los paquetes.

Los secretos solo viven en `.env`, que no se sube al repositorio. En el repositorio solo hay un `.env.example` con valores de prueba. Si gitleaks da un falso positivo, se marca con un comentario `gitleaks:allow` en esa línea. Si el falso positivo está en un fichero generado, o es un valor de prueba con el prefijo `prueba-`, se excluye en `.gitleaks.toml` explicando el motivo.

**Si trabajas con Claude Code**, la configuración del proyecto (`.claude/settings.json`) ya impide que lea o edite `.env`, `*.pem` y `*.key`, y sus hooks aplican las mismas convenciones de ramas y commits.

#### Desplegar Holdpoint con Docker Compose (desde la entrega 2)

Todo el sistema (panel, bff, pasarela, supervisor, PostgreSQL, Redis, migraciones y servidor de ejemplo) arranca en un paso con Docker Compose y datos de prueba, sin cuentas externas (NFR-3, SM-4). Las imágenes se construyen en local a partir de los Dockerfiles del repositorio: no hay un registro de imágenes.

**1. Instalar Docker con Compose.** En Linux, Docker Engine con el plugin de Docker Compose (versión 5.8.1 o posterior, la de la [tabla de stack](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#stack)), siguiendo la [guía oficial de Docker Engine](https://docs.docker.com/engine/install/). En Windows, [Docker Desktop](https://docs.docker.com/desktop/), que ya incluye Compose (NFR-4). Además, git. Para comprobarlo:

```sh
docker version
docker compose version
```

**2. Preparar la configuración.** Desde la raíz del repositorio clonado, una persona copia el fichero de ejemplo (Claude Code no lee ni escribe `.env`):

```sh
cp .env.example .env
```

`.env.example` no lleva variables vacías, sino **valores de prueba que empiezan por `prueba-`** (por ejemplo, `prueba-token-agente-dev`): las contraseñas de PostgreSQL, la clave entre servicios, la clave de cifrado de credenciales, los cuatro usuarios de prueba (uno por rol y uno con los tres) y el token del agente. La lección pide dejar las variables vacías para no exponer valores; aquí se ha preferido lo contrario por dos motivos:

- **Para que quien evalúa arranque sin preguntar** (métrica SM-4 del PRD): con variables vacías tendría que inventar una decena de valores coherentes entre servicios antes de poder entrar en el panel.
- **Porque no son secretos** ([AD-24](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-24--protección-de-secretos-en-el-repositorio-y-en-el-proceso)): son de prueba, tienen poca entropía y no dan acceso a nada fuera de esta instalación local. `.gitleaks.toml` solo excluye ese patrón, así que un secreto real pegado en el fichero sigue saltando en el commit.

**3. Construir y arrancar.**

```sh
docker compose up --build -d
docker compose ps
```

`--build` construye las imágenes desde el código, y hay que repetirlo tras cada actualización. El orden de arranque lo controla el propio compose: `postgres` y `redis` arrancan con su comprobación de salud, `migrations` crea el esquema y los roles de la base de datos y termina, y entonces arrancan `gateway` y `bff`. En `docker compose ps`, `migrations` debe aparecer terminado con código 0 y el resto, en marcha. El supervisor arranca en modo simulado. Para usar un modelo local de Ollama, se añade su perfil (la primera vez necesita internet para descargar el modelo):

```sh
docker compose --profile ollama up --build -d
```

**4. Entrar.** El panel queda en http://localhost:8081, con los usuarios de prueba de `.env.example`. La pasarela atiende a los agentes en http://localhost:8080/mcp.

**5. Conectar Claude Code.** `deploy/claude-code/` tendrá un `.mcp.json` de ejemplo que apunta a la pasarela y toma el token de la variable `HP_AGENT_TOKEN`, sin escribirlo en el fichero, y un `CLAUDE.md` de ejemplo que pide al agente declarar su objetivo al empezar. El token se exporta en la shell desde la que se abre Claude Code, con el mismo valor que el del agente en `.env`:

```sh
export HP_AGENT_TOKEN=<token del agente de .env>
```

Claude Code debe enviar notificaciones de progreso para aguantar la espera de una llamada retenida; un cliente MCP que no las envíe la cortará con su propio límite de tiempo.

**6. Abrir el acceso desde otras máquinas (opcional).** Docker publica solo dos puertos: `8081` (panel) y `8080` (pasarela, solo `/mcp`). Para usarlos desde otro equipo de la red hay que abrirlos en el cortafuegos de la máquina anfitriona:

```sh
# Linux con ufw
sudo ufw allow 8081/tcp
sudo ufw allow 8080/tcp
```

```powershell
# Windows (PowerShell como administrador)
New-NetFirewallRule -DisplayName "Holdpoint" -Direction Inbound -Protocol TCP -LocalPort 8080,8081 -Action Allow
```

Los demás puertos (`8090`, la API interna de la pasarela; `5432`, PostgreSQL; `6379`, Redis) nunca se publican: el aislamiento entre servicios lo da la red de Docker ([AD-15](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-15--el-aislamiento-lo-garantiza-la-red)).

> **Antes de abrir los puertos, cambia en `.env` todas las contraseñas y tokens.** Los valores `prueba-` son públicos en este repositorio: con ellos, cualquiera que llegue a la máquina podría entrar en el panel o usar la pasarela. El MVP está pensado para ejecutarse en local; el despliegue en una red compartida (TLS, mTLS entre servicios, un gestor de secretos) es una decisión aplazada de la arquitectura ([Deferred](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#deferred)).
>
> **Limitación conocida:** la cookie de sesión del panel lleva el atributo `Secure` fuera del entorno de desarrollo ([AD-14](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-14--tres-canales-de-autenticación)), y la arquitectura no define TLS. Los navegadores aceptan esa cookie en `http://localhost`, pero no en `http://<IP>`, así que desde otra máquina el inicio de sesión del panel no funcionará por HTTP. Queda pendiente decidir cómo resolverlo (TLS delante del panel u otra opción); mientras tanto, el panel se usa desde la propia máquina.

**7. Operación.**

```sh
docker compose logs -f gateway     # logs de un servicio (también quedan en el volumen logs)
docker compose stop                # parar sin perder nada
git pull && docker compose up --build -d   # actualizar
```

Los datos viven en el volumen `pgdata` y sobreviven a `stop`, `down`, los reinicios y las actualizaciones. **`docker compose down -v`, `docker volume rm` y `docker system prune --volumes` borran los datos.** Para hacer una copia manual y restaurarla, con el usuario y la base de datos de `.env`:

```sh
# copia
docker compose exec -T postgres pg_dump -U "$POSTGRES_USER" -Fc "$POSTGRES_DB" > holdpoint.dump
# restauración (con gateway y bff parados)
docker compose exec -T postgres pg_restore -U "$POSTGRES_USER" -d "$POSTGRES_DB" --clean --if-exists < holdpoint.dump
```

---

## 2. Arquitectura del Sistema

### **2.1. Diagrama de arquitectura:**
> Usa el formato que consideres más adecuado para representar los componentes principales de la aplicación y las tecnologías utilizadas. Explica si sigue algún patrón predefinido, justifica por qué se ha elegido esta arquitectura, y destaca los beneficios principales que aportan al proyecto y justifican su uso, así como sacrificios o déficits que implica.


### **2.2. Descripción de componentes principales:**

> Describe los componentes más importantes, incluyendo la tecnología utilizada

### **2.3. Descripción de alto nivel del proyecto y estructura de ficheros**

> Representa la estructura del proyecto y explica brevemente el propósito de las carpetas principales, así como si obedece a algún patrón o arquitectura específica.

### **2.4. Infraestructura y despliegue**

> Detalla la infraestructura del proyecto, incluyendo un diagrama en el formato que creas conveniente, y explica el proceso de despliegue que se sigue

### **2.5. Seguridad**

> Enumera y describe las prácticas de seguridad principales que se han implementado en el proyecto, añadiendo ejemplos si procede

### **2.6. Tests**

> Describe brevemente algunos de los tests realizados

---

## 3. Modelo de Datos

### **3.1. Diagrama del modelo de datos:**

> Recomendamos usar mermaid para el modelo de datos, y utilizar todos los parámetros que permite la sintaxis para dar el máximo detalle, por ejemplo las claves primarias y foráneas.


### **3.2. Descripción de entidades principales:**

> Recuerda incluir el máximo detalle de cada entidad, como el nombre y tipo de cada atributo, descripción breve si procede, claves primarias y foráneas, relaciones y tipo de relación, restricciones (unique, not null…), etc.

---

## 4. Especificación de la API

> Si tu backend se comunica a través de API, describe los endpoints principales (máximo 3) en formato OpenAPI. Opcionalmente puedes añadir un ejemplo de petición y de respuesta para mayor claridad

---

## 5. Historias de Usuario

> Documenta 3 de las historias de usuario principales utilizadas durante el desarrollo, teniendo en cuenta las buenas prácticas de producto al respecto.

**Historia de Usuario 1**

**Historia de Usuario 2**

**Historia de Usuario 3**

---

## 6. Tickets de Trabajo

> Documenta 3 de los tickets de trabajo principales del desarrollo, uno de backend, uno de frontend, y uno de bases de datos. Da todo el detalle requerido para desarrollar la tarea de inicio a fin teniendo en cuenta las buenas prácticas al respecto. 

**Ticket 1**

**Ticket 2**

**Ticket 3**

---

## 7. Pull Requests

> Documenta 3 de las Pull Requests realizadas durante la ejecución del proyecto

**Pull Request 1**

**Pull Request 2**

**Pull Request 3**

