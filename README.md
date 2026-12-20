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

La tabla agrupa los requisitos como el PRD (§4). En el reparto en épicas, el registro de eventos (FR-21) se construye en la épica 3, junto con la decisión sobre cada llamada, y la épica 5 lo lee (FR-22 y FR-23).

**La regla de decisión** es el corazón de la pasarela ([PRD, §4.5](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#45-decisión-sobre-cada-llamada)), y se aplica en este orden:

1. Si la política es **bloquear**, el agente recibe un error y la llamada no llega al servidor.
2. Si la herramienta es de **solo lectura** y su política es permitir, pasa directa, sin supervisor.
3. Cualquier otra llamada pasa por el **supervisor**.
4. Si la política es **permitir** (o hay permiso de sesión) y el veredicto es «encaja», pasa.
5. En cualquier otro caso, queda **retenida** hasta que una persona decida o caduque.

**Recorridos.** El PRD los cuenta con un servidor de ejemplo, un gestor de tareas: Lucía registra el servidor y revisa las políticas propuestas (UJ-1); un agente al que se le pide «limpia las tareas duplicadas» intenta borrar una tarea y Lucía rechaza el borrado desde el panel mientras el agente espera (UJ-2); el supervisor retiene un cambio de fecha que la política permitiría, porque no encaja con el objetivo (UJ-3); y Jorge, el auditor, reconstruye la sesión al día siguiente (UJ-4).

**Alcance.** Fuera del MVP quedan el transporte stdio, los recursos y prompts de MCP, OAuth y la gestión de usuarios, la separación por equipos, la nube y la alta disponibilidad, y la edición o baja de servidores. Las ideas que salieron durante la planificación sin entrar en el alcance están en las [líneas futuras](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#73-líneas-futuras): freno automático cuando un agente entra en bucle, hook de Claude Code, credenciales por usuario o torre local, entre otras. El reparto en épicas y el corte de la entrega 2 están en el [PRD, §7.1](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#71-dentro), y las métricas de éxito (SM-1 a SM-5), en el [§8](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#8-métricas-de-éxito).

**Viabilidad y plan por entregas.** El MVP son 25 historias pequeñas en seis épicas (una base y una por historia imprescindible), y cada una se puede construir y probar por separado. Se reparte así:

- **Entrega 2:** la base que conecta todas las piezas y el primer flujo de extremo a extremo. Incluye la validación con Claude Code de los dos supuestos de riesgo (la espera con progreso y el identificador de sesión), la solución con `Holdpoint.Domain` y CI, el compose con PostgreSQL y migraciones, el servidor de ejemplo, el acceso y los roles, y registrar un servidor (épica 1) desde el panel hasta la base de datos.
- **Entrega final:** políticas (épica 2), aprobación en tiempo real (épica 3), supervisor (épica 4), reproducir una sesión (épica 5) y la configuración de ejemplo de Claude Code.

Si el calendario aprieta, el PRD fija el orden de recorte ([§7.4](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#74-prioridad-y-recorte)): primero se simplifica la historia 5 (lista plana de eventos, sin línea de tiempo), después la 2 (políticas manuales, sin propuesta según el riesgo). La aprobación en tiempo real y el supervisor no se recortan, porque son el núcleo del producto.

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

Los secretos solo viven en `.env`, que no se sube al repositorio. En el repositorio solo habrá un `.env.example` con valores de prueba, que llega con el código en la entrega 2. Si gitleaks da un falso positivo, se marca con un comentario `gitleaks:allow` en esa línea. Si el falso positivo está en un fichero generado, o es un valor de prueba con el prefijo `prueba-`, se excluye en `.gitleaks.toml` explicando el motivo.

**Si trabajas con Claude Code**, la configuración del proyecto (`.claude/settings.json`) ya impide que lea o edite `.env`, `*.pem` y `*.key`, y sus hooks aplican las mismas convenciones de ramas y commits.

#### Desplegar Holdpoint con Docker Compose (desde la entrega 2)

Todo el sistema (panel, bff, pasarela, supervisor, PostgreSQL, Redis, migraciones y servidor de ejemplo) arranca en un paso con Docker Compose y datos de prueba, sin cuentas externas (NFR-3, SM-4). Estos pasos describen el sistema completo de la entrega final. Cada servicio entra en el compose con la primera historia que lo usa: en la entrega 2 estarán `postgres`, `migrations`, `sample-server`, `gateway`, `bff` y `panel`; `redis` llega con la aprobación en tiempo real (épica 3), y `supervisor`, con su perfil `ollama`, con la épica 4. Las imágenes se construyen en local a partir de los Dockerfiles del repositorio: no hay un registro de imágenes.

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

**5. Conectar Claude Code.** [`deploy/claude-code/`](deploy/claude-code/README.md) tiene un `.mcp.json` de ejemplo que apunta a la pasarela y toma el token de la variable `HP_AGENT_TOKEN`, sin escribirlo en el fichero, un `managed-settings.json` que solo permite el servidor de Holdpoint y un `CLAUDE.md` que pide al agente declarar su objetivo al empezar (se usan copiados fuera de este repositorio; los pasos y las rutas están en su README). El token se exporta en la shell desde la que se abre Claude Code, con el mismo valor que el del agente en `.env`:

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

La arquitectura completa está en el [Architecture Spine](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md): 24 decisiones (AD-1 a AD-24) que fijan solo lo que dos piezas construidas por separado podrían decidir de forma incompatible, más sus convenciones, el stack con versiones y la estructura del repositorio. Esta sección la resume; cada punto enlaza a su decisión.

### **2.1. Diagrama de arquitectura:**

```mermaid
flowchart LR
  agent["Agente de IA<br/>(Claude Code)"] -->|"MCP por HTTP<br/>Bearer + holdpoint_session"| gateway
  browser["Navegador"] -->|"HTTP"| panel

  subgraph holdpoint [Holdpoint]
    panel["panel<br/>React + Vite, servido por nginx"] -->|"/api REST<br/>/hubs SignalR"| bff["bff<br/>ASP.NET Core"]
    bff -->|"HTTP interno + clave de servicio<br/>(alta y relectura de servidores)"| gateway["gateway<br/>ASP.NET Core + SDK de MCP<br/>Core: motor de decisión<br/>Adapters: MCP, BD, Redis, supervisor"]
    gateway -->|"POST /verdicts"| supervisor["supervisor<br/>ASP.NET Core<br/>simulado u Ollama"]
    supervisor -.->|"opcional"| ollama["Ollama<br/>(modelo local)"]
    gateway --> pg[("PostgreSQL<br/>única fuente de verdad")]
    bff --> pg
    gateway <-->|"avisos pub/sub"| redis[("Redis<br/>solo avisa")]
    bff <-->|"avisos + backplane de SignalR"| redis
    migrations["migrations<br/>DbUp"] --> pg
  end

  gateway -->|"MCP por HTTP<br/>con la credencial del servidor"| servers["Servidores MCP<br/>(en el MVP, el gestor de tareas de ejemplo)"]
```

Las flechas son las únicas dependencias permitidas: el panel solo habla con el bff; el bff no llega a los servidores MCP ni al supervisor; solo la gateway llega a los servidores, y es la única que tiene sus credenciales. Los tres servicios .NET comparten la biblioteca `Holdpoint.Domain` con los enumerados y las reglas comunes, y el panel usa un `enums.ts` generado desde ella.

**Patrón.** Servicios distribuidos sobre una base de datos compartida, con un único servicio escritor por tabla ([AD-3](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-3--un-único-servicio-escribe-en-cada-tabla)). Dentro de cada servicio, el patrón que mejor encaja con su papel: la gateway en puertos y adaptadores (hexagonal), con el motor de decisión puro y sin E/S en `Core/`; el bff como *backend for frontend* del panel, en capas ([AD-21](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-21--el-bff-backend-exclusivo-del-panel-en-capas)); y el supervisor como una capa fina sin estado. PostgreSQL manda, también sobre el reloj; Redis solo avisa de los cambios ([AD-2](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-2--postgresql-manda-redis-solo-avisa)).

**Por qué esta arquitectura.** El producto tiene tres exigencias que la condicionan: el agente no puede saltarse la pasarela (NFR-1), las credenciales de los servidores no pueden salir de ella (NFR-2) y una llamada retenida puede esperar minutos con la petición del agente abierta mientras una persona decide desde otro sitio. Separar la gateway del bff deja la superficie expuesta al agente reducida a MCP y aísla las credenciales; la base de datos compartida con un escritor por tabla evita la complejidad de un bus de eventos sin perder el control de quién cambia qué.

**Beneficios:**
- **Seguridad por construcción.** Solo la gateway tiene las credenciales y llega a los servidores, y la red de Docker impide que el agente vaya directo (lo comprueba la prueba SM-2).
- **El núcleo se prueba sin infraestructura.** El motor de decisión es una función pura en `Gateway.Core`, con las reglas de FR-11 en orden; se cubre con pruebas unitarias sin base de datos ni red.
- **Una sola verdad.** Todo el estado de negocio vive en PostgreSQL. Si se pierde un aviso de Redis no se pierde ninguna decisión: quien recibe el aviso vuelve a leer la fila, y la gateway relee sus llamadas abiertas cada 10 s.
- **Reglas compartidas sin duplicar.** Clasificación, política propuesta, transiciones de estado, ocultación de argumentos y textos de error al agente viven una sola vez en `Holdpoint.Domain`.
- **Preparada para crecer.** Ningún servicio guarda estado de negocio en memoria, así que nada impide tener varias réplicas más adelante.

**Sacrificios y déficits:**
- **Más piezas que un monolito** para un MVP: seis servicios propios más PostgreSQL, Redis y, opcionalmente, Ollama. Se compensa con el arranque en un paso con Docker Compose.
- **La base de datos compartida acopla los servicios al esquema.** Se mitiga con un único dueño del esquema (las migraciones), un rol de PostgreSQL por servicio con permisos solo sobre sus tablas y todo el SQL revisable en `db/`.
- **Una llamada retenida queda atada a la réplica que la recibió**, porque es esa petición HTTP la que espera. Con una réplica por servicio no importa; la alta disponibilidad queda aplazada.
- **Sin alta disponibilidad ni TLS** en el MVP, que es local ([Deferred](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#deferred)).
- **La espera depende del cliente MCP:** el agente debe enviar `progressToken` para que el progreso evite su límite de tiempo. La prueba de concepto lo observó con Claude Code, y la primera historia de la entrega 2 lo valida antes de construir nada.

**La llamada retenida**, el flujo central (UJ-2), recorre todas las piezas:

```mermaid
sequenceDiagram
  participant A as Agente
  participant G as gateway
  participant S as supervisor
  participant DB as PostgreSQL
  participant R as Redis
  participant B as bff
  participant P as panel
  A->>G: tools/call delete_task (Bearer, holdpoint_session)
  G->>G: resolver la sesión, ocultar argumentos sensibles, aplicar el motor
  G->>S: POST /verdicts (objetivo, herramienta, argumentos ocultos)
  S-->>G: veredicto y explicación
  G->>DB: tool_calls + held_calls (Pending) + eventos, en una transacción
  G->>R: calls:held {id}
  R->>B: calls:held {id}
  B->>P: callHeld (SignalR): aparece en la Bandeja
  loop cada 10 s
    G-->>A: notifications/progress («Esperando aprobación…»)
    G->>DB: releer la llamada y renovar el arrendamiento
  end
  P->>B: POST /api/calls/{id}/approve
  B->>DB: UPDATE … WHERE Pending y en plazo + CallApproved
  B->>R: calls:resolved {id}
  R->>G: calls:resolved {id}
  G->>DB: releer y reclamar el reenvío (forwarded_at)
  G->>G: comprobar que no se ha bloqueado mientras esperaba
  G-->>A: progreso mientras el servidor ejecuta
  G->>DB: ToolResponded
  G-->>A: resultado de la herramienta
```

Si nadie decide en la espera máxima, la gateway pasa la llamada a `Expired` y el agente recibe un error que lo dice; si el agente abandona, pasa a `CancelledByAgent`. Dos responsables que deciden a la vez no se pisan: cada transición es un `UPDATE` condicionado y gana el primero ([AD-4](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-4--máquina-de-estados-de-la-llamada-retenida)).

### **2.2. Descripción de componentes principales:**

| Componente | Tecnología | Responsabilidad |
| --- | --- | --- |
| **gateway** (pasarela) | .NET 10, ASP.NET Core, SDK oficial de MCP para C# (`ModelContextProtocol.AspNetCore`), Dapper sobre Npgsql | Servidor MCP para los agentes (`/mcp`, en modo sin estado) y cliente MCP de los servidores registrados. Autentica al agente, resuelve su sesión con `declare_goal` y `holdpoint_session` ([AD-6](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-6--sesión-con-identificador-emitido-por-la-gateway-transporte-sin-estado)), oculta los argumentos sensibles, aplica el motor de decisión ([AD-7](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-7--motor-de-decisión-en-el-núcleo-de-la-gateway)), mantiene la espera con progreso ([AD-5](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-5--espera-con-la-llamada-abierta-y-progreso-camino-a)), reenvía las llamadas y escribe el registro de eventos. Es la única con las credenciales cifradas de los servidores |
| **bff** (backend del panel) | .NET 10, ASP.NET Core (controladores MVC), SignalR con backplane de Redis, Dapper, `Microsoft.AspNetCore.OpenApi` | API REST y hub de tiempo real del panel, hechos a la medida de sus pantallas. Inicio de sesión con cookie y roles, aprobación y rechazo, políticas, ajustes y lectura de sesiones. El alta de servidores la delega en la gateway. Genera el contrato OpenAPI al compilar ([AD-20](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-20--el-código-genera-el-contrato-openapi)) |
| **supervisor** | .NET 10, ASP.NET Core, OllamaSharp | Servicio sin estado con un endpoint, `POST /verdicts`: compara la llamada con el objetivo y devuelve «encaja» o «no encaja» con una explicación. Modo simulado (reglas deterministas en configuración, el modo por defecto) o con un modelo local de Ollama, sin claves de API ([AD-8](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-8--supervisor-como-servicio-sin-estado)) |
| **panel** | React 19, TypeScript, Vite, React Router, TanStack Query, cliente de SignalR, CSS Modules con los tokens de DESIGN.md, Storybook; servido por nginx | Las ocho pantallas de la UX. Componentes propios en tres capas (`ui/`, `components/`, `pages/`), sin librería de componentes ([AD-23](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-23--panel-por-componentes-reutilizables)). nginx sirve los estáticos y hace de proxy de `/api` y `/hubs` al bff: mismo origen y sin CORS |
| **Holdpoint.Domain** | Biblioteca .NET sin dependencias de infraestructura | Enumerados de todo el sistema y las reglas que deben coincidir en todos los servicios: clasificación, política propuesta, transiciones de la llamada retenida, ocultación y textos de error al agente ([AD-9](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-9--biblioteca-compartida-holdpointdomain)) |
| **migrations** | Ejecutable .NET con DbUp | Aplica las migraciones SQL de `db/migrations/` (esquema, roles y permisos) y termina antes de que arranquen gateway y bff. Es el único dueño del esquema ([AD-12](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-12--un-único-dueño-del-esquema)) |
| **sample-server** | .NET 10, SDK de MCP | Servidor MCP de ejemplo, un gestor de tareas en memoria con tareas duplicadas para la demo y cinco herramientas de riesgo distinto: `list_tasks`, `create_task`, `edit_task`, `archive_task` y `delete_task` |
| **PostgreSQL 18** | — | Única fuente de verdad del estado y del tiempo (`clock_timestamp()`). Cada servicio entra con su propio rol |
| **Redis 8** | — | Avisos entre gateway y bff (solo llevan el `id` afectado) y backplane de SignalR |
| **Ollama** (opcional) | — | Modelo local para el supervisor real, con el perfil `ollama` de Compose |

**Stack tecnológico.** Backend en .NET 10 (LTS) con ASP.NET Core; acceso a datos con Dapper y SQL escrito a mano en `db/`, sin ORM ([AD-22](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-22--todo-el-sql-vive-en-db-fuera-del-código)); logs con Serilog. Frontend en React 19 con TypeScript y Vite. PostgreSQL 18, Redis 8 y Ollama, todo con Docker Compose. Pruebas con xUnit v3, Testcontainers, Vitest, Testing Library y Playwright. La tabla con la versión exacta de cada pieza está en la [arquitectura (Stack)](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#stack).

**Por qué este stack.** .NET 10 tiene un SDK oficial de MCP con transporte HTTP, y la prueba de concepto (24 y 25 de noviembre) confirmó con él que Claude Code usa las herramientas a través de la pasarela y aguanta una llamada retenida más de 60 s; React con Vite es la opción más extendida para un panel de una sola página; PostgreSQL da transacciones y `UPDATE` condicionados para la máquina de estados, y Redis, un pub/sub ligero que SignalR ya sabe usar como backplane. Ollama permite un supervisor con un LLM real sin claves de API ni cuentas externas.

### **2.3. Descripción de alto nivel del proyecto y estructura de ficheros**

Es un monorepo: código, documentación y el arnés de trabajo con IA viven juntos. En la entrega 1 solo existen la documentación y el arnés:

```text
README.md, Prompts.md     # ficha de la entrega y registro del uso de la IA
CLAUDE.md                 # instrucciones del proyecto para Claude Code
_bmad/                    # instalación de BMAD 6.12 (no se edita); su configuración propia, en _bmad/custom/
_bmad-output/             # artefactos de BMAD: brief, PRD, UX, arquitectura y épicas
docs/                     # lo que BMAD no genera: visión, plan, modelo de datos, API y OpenAPI, capturas
.claude/                  # arnés de Claude Code: permisos, hooks, skills propias y scripts
.githooks/                # convenciones de ramas y commits, y gitleaks
.gitleaks.toml            # exclusiones de gitleaks con su motivo
```

Desde la entrega 2 se añade el código, con esta estructura ([arquitectura, Repositorio](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#repositorio)):

```text
Holdpoint.sln
docker-compose.yml, .env.example   # arranque en un paso desde la raíz
db/
  migrations/             # esquema, roles y permisos: V001__initial_schema.sql…
  queries/{gateway,bff}/  # una consulta por fichero: held_calls_approve.sql…
src/
  Holdpoint.Domain/       # reglas y enumerados compartidos
  Holdpoint.Data.Migrations/
  Holdpoint.Gateway/      # Core/ (motor de decisión) y Adapters/ (MCP, PostgreSQL, Redis, supervisor)
  Holdpoint.Bff/          # Controllers/, Presentation/, Transformers/, Services/, Data/
  Holdpoint.Supervisor/
  Holdpoint.SampleServer/
  panel/                  # React: src/ui, src/components, src/pages; src/domain/enums.ts generado
tests/
  Holdpoint.<Proyecto>.Tests/   # unitarias e integración, una por proyecto de src/
  smoke/                  # comprobaciones de infraestructura en bash
  Holdpoint.E2E/          # agente con guion fijo y Playwright contra el compose
  supervisor-cases/       # pares objetivo + llamada para medir el supervisor
deploy/
  nginx/
  claude-code/            # .mcp.json, managed-settings.json y CLAUDE.md de ejemplo
.github/workflows/        # integración continua en Linux y Windows
```

Las carpetas siguen los patrones de 2.1: la gateway separa `Core/` de `Adapters/` (hexagonal) y el bff, sus cinco capas; todo el SQL vive en `db/`, fuera del código, para que se pueda revisar y para que cada servicio solo cargue sus consultas; y cada proyecto de `src/` tiene su proyecto de pruebas.

### **2.4. Infraestructura y despliegue**

El MVP se despliega en local, en una sola máquina, con Docker Compose (Linux, o Windows con Docker Desktop). No hay nube ni alta disponibilidad: es una decisión del PRD ([§6](_bmad-output/planning-artifacts/prds/prd-holdpoint-2026-11-26/prd.md#6-no-objetivos)).

```mermaid
flowchart LR
  agent["Claude Code"] -->|":8080 /mcp"| gateway
  browser["Navegador"] -->|":8081"| panel["panel (nginx)"]
  subgraph internal ["red internal (sin puertos publicados)"]
    panel --> bff
    bff -->|":8090 /internal"| gateway
    gateway --> supervisor
    supervisor -.-> ollama["ollama (perfil opcional)"]
    gateway --> postgres[("postgres<br/>volumen pgdata")]
    bff --> postgres
    gateway --> redis[(redis)]
    bff --> redis
    migrations --> postgres
  end
  subgraph servers ["red servers"]
    gateway --> sample["sample-server"]
  end
```

- **Dos puertos publicados:** `8080` (la pasarela, solo `/mcp`) y `8081` (el panel). Las rutas internas de la gateway responden solo en `8090`, dentro de la red `internal`.
- **Dos redes:** `internal`, para los servicios de Holdpoint, y `servers`, que solo comparten la gateway y el servidor de ejemplo. Así, el agente no puede llamar directamente al servidor MCP ([AD-15](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-15--el-aislamiento-lo-garantiza-la-red)).
- **Orden de arranque:** `postgres` y `redis` con comprobación de salud; `migrations` espera a `postgres` y termina; `gateway` y `bff` esperan a que `migrations` termine bien.
- **Persistencia:** volúmenes con nombre `pgdata` (datos) y `logs` (logs en JSON, con 30 días de retención), sin montar carpetas del proyecto.
- **Configuración:** variables `HP_*` desde `.env`, copia de `.env.example` (ver [1.4](#14-instrucciones-de-instalación)).
- **Proceso de despliegue:** `docker compose up --build -d` construye las imágenes desde el código y arranca todo; para actualizar, `git pull` y el mismo comando. Los pasos completos están en [1.4](#14-instrucciones-de-instalación).
- **Integración continua** (GitHub Actions, desde la entrega 2): compilación y pruebas unitarias en Linux y Windows; en Linux, además, integración, humo, extremo a extremo contra el compose, Vitest, ESLint, compilación de Storybook, prueba de contrato del OpenAPI, búsqueda de SQL fuera de `db/` y gitleaks sobre todo el historial.

### **2.5. Seguridad**

| Práctica | Qué hace | Decisión |
| --- | --- | --- |
| La pasarela es el único camino | El servidor MCP solo es accesible desde la red `servers`, que comparte con la gateway. Una llamada directa falla, y lo comprueba una prueba (SM-2) | [AD-15](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-15--el-aislamiento-lo-garantiza-la-red), NFR-1 |
| Credenciales solo en la gateway, cifradas | La credencial de cada servidor se cifra con AES-GCM antes de guardarla; la clave solo la tiene la gateway, y el rol del bff no puede leer esa columna. Nunca aparece en una respuesta, un log ni un evento. Ejemplo: tras registrar el servidor, la API devuelve `hasCredential: true`, nunca el valor | [AD-10](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-10--solo-la-gateway-tiene-las-credenciales-de-los-servidores), NFR-2 |
| Argumentos sensibles ocultos una sola vez, a la entrada | La gateway sustituye por `"••••••"` las claves sensibles (`password`, `token`, `secret`, `api_key`, configurables) en cualquier nivel del JSON, antes de guardar, registrar en logs, enviar al supervisor o avisar al panel. Solo el servidor MCP recibe los valores originales | [AD-11](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-11--se-oculta-una-vez-a-la-entrada) |
| Tres canales de autenticación | Navegador → bff con cookie `HttpOnly`, `SameSite=Strict` y roles como claims; agente → gateway con `Authorization: Bearer` (sin token, `401` y no ve herramientas); servicio → servicio con una clave compartida en cabecera y solo en la red interna. Las contraseñas y los tokens solo se guardan en memoria como hash | [AD-14](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-14--tres-canales-de-autenticación) |
| Permisos por rol | Cada endpoint y cada pantalla exigen un rol: sin sesión, `401`; sin el rol, `403`, y la pantalla no aparece en la navegación | FR-2 |
| Mínimo privilegio en la base de datos | Cada servicio se conecta con su propio rol de PostgreSQL, con escritura solo en sus tablas. El registro de eventos es de solo inserción | [AD-3](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-3--un-único-servicio-escribe-en-cada-tabla), [AD-13](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-13--tablas-de-estado-y-registro-de-eventos-de-solo-inserción) |
| Sin inyección SQL | Todas las consultas usan parámetros con nombre, nunca texto concatenado | [AD-22](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-22--todo-el-sql-vive-en-db-fuera-del-código) |
| Ante la duda, retener | Si el supervisor falla o tarda, o la sesión no tiene objetivo, la llamada queda retenida; nunca pasa por defecto | [AD-8](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-8--supervisor-como-servicio-sin-estado), FR-19 |
| Sin secretos en el repositorio, en cuatro capas | 1) Claude Code no puede leer ni editar `.env`, `*.pem` ni `*.key`, y su hook bloquea los comandos que los nombran; 2) gitleaks en el `pre-commit` de git; 3) gitleaks sobre todo el historial en CI; 4) un revisor de secretos en la revisión de código de BMAD. En el repositorio solo está `.env.example`, con valores de prueba `prueba-` | [AD-24](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-24--protección-de-secretos-en-el-repositorio-y-en-el-proceso) |

Las capas 1 y 2 ya funcionan en la entrega 1: el repositorio es público y los hooks protegen cada commit desde el primer día.

### **2.6. Tests**

Todavía no hay código, así que no hay pruebas ejecutadas. La estrategia está fijada en la arquitectura ([convención «Pruebas»](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#consistency-conventions)) y cada criterio de aceptación de las historias es una prueba:

- **TDD obligatorio, con pruebas escritas por un subagente aislado.** Para cada historia, un subagente que solo lee la especificación escribe una prueba por criterio de aceptación antes del código, y el agente que implementa no puede cambiarlas. Lo impone la configuración de BMAD en `_bmad/custom/`.
- **Unitarias** (xUnit v3), sin E/S: el motor de decisión con cada rama de FR-11, la clasificación según las anotaciones (por ejemplo, una herramienta con `readOnlyHint: true` es `ReadOnly`, y una sin anotaciones, `Unannotated`), la política propuesta, las transiciones de la llamada retenida, la ocultación de argumentos y los transformadores del bff. En el panel, Vitest y Testing Library para cada componente en cada estado, con el teclado y los *callbacks*.
- **Integración** contra PostgreSQL y Redis reales con Testcontainers: repositorios, consultas de `db/`, las transiciones condicionadas (dos responsables que aprueban a la vez: solo gana uno) y el reenvío único de una llamada aprobada. El bff se prueba en memoria con un doble de la gateway.
- **Contrato:** el OpenAPI que genera el bff se compara con el publicado en `docs/openapi.yaml`.
- **Humo** en bash para la infraestructura: el compose, el orden de arranque, las redes y las migraciones.
- **Extremo a extremo** contra el compose completo: un agente con guion fijo intenta borrar una tarea, la llamada queda retenida, un responsable la aprueba por la API del bff pasados 70 s y el agente recibe el resultado (SM-1); y una llamada directa al servidor de ejemplo falla (SM-2). Otra prueba recorre el panel como lo haría una persona: con Playwright y Chromium, un responsable entra, abre la Bandeja y aprueba la llamada retenida del agente, que recibe el resultado.
- **Supervisor con un LLM real**, con criterios flexibles: unos 20 pares «objetivo + llamada», al menos 10 contrarios al objetivo, sobre los que se mide que el supervisor con Ollama marque como «no encaja» al menos el 90 % de los contrarios (SM-3) sin pasar del 20 % de falsas alarmas (SM-C1). Se comprueba el veredicto, no el texto exacto de la explicación. En el resto de pruebas, el supervisor va en modo simulado, con respuestas deterministas.

---

## 3. Modelo de Datos

El modelo completo, con cada columna, sus índices, las transiciones de estado y la forma de cada evento, está en [docs/modelo-datos.md](docs/modelo-datos.md). Base de datos: PostgreSQL 18. Convenciones comunes a todas las tablas:

- **Identificadores** UUID v7, salvo `session_events.seq` (`bigint` de identidad, que da el orden del registro) y `settings.id` (`int`, siempre `1`).
- **Claves foráneas** con el nombre de la tabla a la que apuntan más `_id` (`sessions_id` apunta a `sessions`) y `ON DELETE RESTRICT`: el MVP no borra servidores, herramientas ni sesiones, y el registro de eventos nunca se borra.
- **Enumerados** como `smallint`, empezando en 1, con un `CHECK` del rango válido. Su única definición está en `Holdpoint.Domain`.
- **Fechas** en UTC (`timestamptz`), puestas siempre por PostgreSQL con `clock_timestamp()`.
- **Usuarios y agentes no están en la base de datos:** vienen de la configuración. Las columnas que dicen quién hizo algo (`decided_by`, `granted_by`, `updated_by`, `actor`) guardan su nombre visible en ese momento.
- **Esquema, roles y permisos** solo en las migraciones SQL de `db/migrations/`. Cada tabla tiene un único servicio que escribe en ella, y PostgreSQL lo impone con un rol por servicio (`hp_gateway`, `hp_bff`).

### **3.1. Diagrama del modelo de datos:**

```mermaid
erDiagram
  servers ||--o{ tools : "servers_id"
  tools ||--o| tool_settings : "tools_id"
  sessions ||--o{ tool_calls : "sessions_id"
  tools ||--o{ tool_calls : "tools_id"
  tool_calls ||--o| held_calls : "tool_calls_id"
  sessions ||--o{ session_grants : "sessions_id"
  tools ||--o{ session_grants : "tools_id"
  held_calls ||--o| session_grants : "held_calls_id"
  sessions ||--o{ session_events : "sessions_id"
  tool_calls |o--o{ session_events : "tool_calls_id"

  servers {
    uuid id PK
    text name UK "not null, collation ci_ai, max 100"
    text url "not null, max 2048"
    bytea credential_encrypted "not null, AES-GCM"
    timestamptz created_at "not null"
    timestamptz tools_read_at "not null"
  }
  tools {
    uuid id PK
    uuid servers_id FK "not null"
    text name "not null, UK con servers_id y UK parcial si is_active"
    text description "null"
    jsonb input_schema "not null"
    jsonb annotations "null"
    smallint derived_classification "not null"
    bool is_active "not null, CHECK is_active = (retired_at IS NULL)"
    timestamptz discovered_at "not null"
    timestamptz retired_at "null"
  }
  tool_settings {
    uuid tools_id PK, FK
    smallint classification_override "null"
    smallint policy_override "null"
    text updated_by "not null"
    timestamptz updated_at "not null"
  }
  settings {
    int id PK "CHECK id = 1"
    int max_wait_minutes "not null, default 5, CHECK 1 a 30"
    text updated_by "null"
    timestamptz updated_at "not null"
  }
  sessions {
    uuid id PK
    smallint kind "not null, Declared o Implicit"
    text agent_name "not null, UK parcial si Implicit"
    text current_goal "null, CHECK solo en Declared, max 1000"
    timestamptz started_at "not null"
    timestamptz last_activity_at "not null"
  }
  tool_calls {
    uuid id PK
    uuid sessions_id FK "not null"
    uuid tools_id FK "not null"
    jsonb arguments_redacted "not null"
    text goal_applied "null"
    smallint classification_applied "not null"
    smallint policy_applied "not null"
    smallint policy_source "not null"
    bool session_grant_applied "not null"
    smallint verdict "null"
    text verdict_explanation "null, max 300"
    smallint outcome "not null, default InProgress"
    timestamptz received_at "not null"
    timestamptz forwarded_at "null"
    timestamptz lease_until "null"
    timestamptz completed_at "null"
  }
  held_calls {
    uuid tool_calls_id PK, FK
    smallint status "not null, default Pending"
    timestamptz held_at "not null"
    timestamptz expires_at "not null, CHECK > held_at"
    timestamptz lease_until "not null"
    text decided_by "null"
    timestamptz decided_at "null"
    text rejection_reason "null, max 500"
    bool session_grant "not null"
  }
  session_grants {
    uuid id PK
    uuid sessions_id FK "not null, UK con tools_id"
    uuid tools_id FK "not null"
    uuid held_calls_id FK "not null"
    text granted_by "not null"
    timestamptz granted_at "not null"
  }
  session_events {
    bigint seq PK "identity"
    uuid id UK "not null"
    uuid sessions_id FK "not null"
    uuid tool_calls_id FK "null"
    smallint type "not null"
    text actor "not null"
    jsonb payload "not null"
    timestamptz occurred_at "not null"
  }
  data_protection_keys {
    uuid id PK
    text friendly_name UK "not null"
    text xml "not null"
    timestamptz created_at "not null"
  }
```

`schema_versions`, la tabla con la que DbUp anota las migraciones aplicadas, no aparece porque no es del dominio.

### **3.2. Descripción de entidades principales:**

| Entidad | Qué representa | Claves y relaciones | Restricciones principales | Escribe |
| --- | --- | --- | --- | --- |
| `servers` | Servidor MCP registrado (FR-3) | PK `id`. 1 a 0..n con `tools` | `name` único sin distinguir mayúsculas ni acentos (intercalación ICU `ci_ai`: «Gestor» = «géstor»), 100 caracteres; `url` de 2048 como máximo; `credential_encrypted` cifrada con AES-GCM, que el rol del bff no puede leer | gateway |
| `tools` | Herramienta tal como la declara el servidor (FR-4, FR-5) | PK `id`; FK `servers_id` → `servers`. 1 a 0..1 con `tool_settings`, 1 a 0..n con `tool_calls` y `session_grants` | Único (`servers_id`, `name`) y único parcial (`name`) `WHERE is_active`: dos servidores activos no pueden ofrecer la misma herramienta. `derived_classification` sale de las anotaciones; una herramienta que el servidor ya no ofrece se retira (`is_active = false`), no se borra | gateway |
| `tool_settings` | Lo que el administrador cambia de una herramienta (FR-6, FR-8); solo hay fila si cambió algo | PK y FK `tools_id` → `tools` (1 a 0..1) | `classification_override` y `policy_override` admiten `NULL`: sin valor, vale la clasificación derivada y la política propuesta, que se calcula y no se guarda | bff |
| `settings` | Ajustes generales: la espera máxima (FR-16) | PK `id` | Una sola fila (`CHECK id = 1`), creada por la migración; `max_wait_minutes` de 1 a 30, 5 por defecto | bff |
| `sessions` | Sesión de un agente (FR-9, FR-10) | PK `id`, que es el `holdpoint_session` que devuelve `declare_goal`. 1 a 0..n con `tool_calls`, `session_grants` y `session_events` | `kind`: `Declared` (la abre `declare_goal`) o `Implicit` (sin objetivo, una por agente: único parcial sobre `agent_name`). `current_goal` obligatorio en las declaradas y nulo en las implícitas (`CHECK`) | gateway |
| `tool_calls` | Cada llamada a una herramienta y cómo terminó | PK `id`; FK `sessions_id` → `sessions` y `tools_id` → `tools`. 1 a 0..1 con `held_calls` | Guarda los valores con los que se decidió (objetivo, clasificación, política, veredicto), con los argumentos ya ocultos. `outcome` empieza en `InProgress` y termina en uno de siete finales (`Forwarded`, `Blocked`, `Rejected`, `Expired`…); varios `CHECK` atan `forwarded_at`, `lease_until` y `completed_at` al `outcome` | gateway |
| `held_calls` | Llamada retenida, a la espera de una persona (FR-13 a FR-17) | PK y FK `tool_calls_id` → `tool_calls` (1 a 0..1). 1 a 0..1 con `session_grants` | `status`: `Pending` → `Approved`, `Rejected`, `Expired` o `CancelledByAgent`, todos finales. `CHECK`: `decided_by` solo en aprobadas o rechazadas, `rejection_reason` (500 caracteres) solo en rechazadas, `expires_at > held_at` | gateway inserta; los dos cambian el estado, solo con `UPDATE` condicionados |
| `session_grants` | Permiso de sesión: la herramienta queda permitida el resto de la sesión (FR-15) | PK `id`; FK `sessions_id`, `tools_id` y `held_calls_id` (la aprobación que lo concedió) | Único (`sessions_id`, `tools_id`): un permiso por sesión y herramienta | bff |
| `session_events` | Registro de eventos de la sesión, de solo inserción (FR-21, FR-23) | PK `seq` (identidad, da el orden); `id` único; FK `sessions_id` → `sessions` y `tool_calls_id` → `tool_calls` (nula en `GoalDeclared`) | Ningún rol tiene `UPDATE` ni `DELETE`. `type` es uno de 12 eventos (`GoalDeclared`, `CallReceived`, `PolicyApplied`, `VerdictIssued`, `CallHeld`, `CallApproved`, `CallRejected`…), y `payload` (`jsonb`) lleva los datos de cada tipo | los dos, solo insertan |
| `data_protection_keys` | Claves con las que el bff firma la cookie del panel, para que sobrevivan a los reinicios | PK `id` | `friendly_name` único | bff |

**Enumerados.** `Classification` (`ReadOnly`, `Normal`, `Destructive`, `Unannotated`), `Policy` (`Allow`, `Block`, `RequireApproval`), `Verdict` (`Fits`, `DoesNotFit`, `Unavailable`), `HeldCallStatus`, `CallOutcome`, `SessionEventType` y otros seis. El número de cada valor está en [docs/modelo-datos.md](docs/modelo-datos.md#enumerados).

**Cómo encaja con las historias.** El alta de un servidor (historia 1) escribe `servers` y `tools` en una sola transacción. Cada llamada del agente crea su `tool_calls` y sus eventos; si se retiene, una `held_calls` (historia 3). Al aprobar, el bff cambia el estado de `held_calls` e inserta `CallApproved`, y, con permiso de sesión, una `session_grants`. Recorrer una sesión (historia 5) es leer `session_events` por `sessions_id` en el orden de `seq`.

---

## 4. Especificación de la API

Holdpoint tiene tres superficies: el **MCP de la gateway**, que usan los agentes (con la herramienta propia `declare_goal`); la **API REST del bff**, que usa solo el panel, más su hub de tiempo real (SignalR); y las **API internas** entre servicios. El contrato completo de las tres está en [docs/api.md](docs/api.md).

Estos son los tres endpoints principales de la API REST, uno por cada historia que recorre el flujo: registrar un servidor (historia 1), aprobar una llamada retenida (historia 3) y recorrer una sesión (historia 5). El OpenAPI 3.1 de abajo es un extracto del objetivo escrito a mano, [docs/openapi-objetivo.yaml](docs/openapi-objetivo.yaml), que tiene además todas las respuestas de error con su ejemplo. Desde la entrega 2, el contrato lo genera el código del bff al compilar ([AD-20](_bmad-output/planning-artifacts/architecture/architecture-holdpoint-2026-11-28/ARCHITECTURE-SPINE.md#ad-20--el-código-genera-el-contrato-openapi)) y cada historia comprueba que coincide con el objetivo en su endpoint.

Convenciones: JSON en camelCase, fechas ISO 8601 en UTC, enumerados como números (con su nombre en `x-enum-varnames`) y errores como `ProblemDetails` (RFC 9457) con un `code` numérico estable y su texto `codeDesc`. Todos los endpoints exigen la cookie de sesión del panel y un rol: sin sesión responden `401`, y sin el rol, `403`.

```yaml
openapi: 3.1.0
info:
  title: Holdpoint, API REST del panel
  version: 0.1.0
servers:
  - url: http://localhost:8081   # nginx del panel hace de proxy de /api hacia el bff
security:
  - panelCookie: []

paths:
  /api/servers:
    post:
      operationId: registerServer
      summary: Registrar un servidor MCP
      description: |
        Rol: administrador (FR-3). El bff reenvía el alta a la gateway, que se
        conecta al servidor, lee sus herramientas, las clasifica y lo guarda
        todo en una transacción. Si algo falla, no se guarda nada. La
        credencial se cifra en la gateway y nunca vuelve en una respuesta.
      requestBody:
        required: true
        content:
          application/json:
            schema: { $ref: '#/components/schemas/RegisterServerRequest' }
      responses:
        '201':
          description: Servidor registrado, con sus herramientas activas
          headers:
            Location: { schema: { type: string } }
          content:
            application/json:
              schema: { $ref: '#/components/schemas/Server' }
        '400': { $ref: '#/components/responses/Problem' }  # invalid_request
        '401': { $ref: '#/components/responses/Problem' }  # unauthenticated
        '403': { $ref: '#/components/responses/Problem' }  # forbidden
        '409': { $ref: '#/components/responses/Problem' }  # server_name_taken, tool_conflict
        '422': { $ref: '#/components/responses/Problem' }  # server_unreachable, not_an_mcp_server, server_credential_rejected
        '503': { $ref: '#/components/responses/Problem' }  # gateway_unavailable

  /api/calls/{id}/approve:
    post:
      operationId: approveCall
      summary: Aprobar una llamada retenida
      description: |
        Rol: responsable (FR-14). Pasa la llamada de Pending a Approved con un
        UPDATE condicionado: solo si sigue pendiente, en plazo y con el agente
        esperando. Si dos responsables deciden a la vez, gana el primero y el
        segundo recibe 409 con el estado real. Con sessionGrant, la herramienta
        queda permitida el resto de la sesión (FR-15). Después, la gateway
        reenvía la llamada al servidor; esta respuesta no espera al resultado.
      parameters:
        - { name: id, in: path, required: true, schema: { type: string, format: uuid } }
      requestBody:
        required: true
        content:
          application/json:
            schema: { $ref: '#/components/schemas/ApproveCallRequest' }
      responses:
        '200':
          description: Llamada aprobada
          content:
            application/json:
              schema: { $ref: '#/components/schemas/HeldCallResponse' }
        '400': { $ref: '#/components/responses/Problem' }  # invalid_request
        '401': { $ref: '#/components/responses/Problem' }  # unauthenticated
        '403': { $ref: '#/components/responses/Problem' }  # forbidden
        '404': { $ref: '#/components/responses/Problem' }  # call_not_found
        '409':                                             # already_resolved
          description: Ya no está pendiente; item trae su estado real
          content:
            application/problem+json:
              schema:
                allOf:
                  - { $ref: '#/components/schemas/ProblemDetails' }
                  - { $ref: '#/components/schemas/HeldCallResponse' }

  /api/sessions/{id}/events:
    get:
      operationId: listSessionEvents
      summary: Recorrer una sesión evento a evento
      description: |
        Rol: auditor o responsable (FR-23). Devuelve el registro de eventos de
        la sesión, de solo inserción, en el orden de seq, con los argumentos
        sensibles ya ocultos.
      parameters:
        - { name: id, in: path, required: true, schema: { type: string, format: uuid } }
      responses:
        '200':
          description: Eventos de la sesión, en orden
          content:
            application/json:
              schema:
                type: array
                items: { $ref: '#/components/schemas/SessionEvent' }
        '401': { $ref: '#/components/responses/Problem' }  # unauthenticated
        '403': { $ref: '#/components/responses/Problem' }  # forbidden
        '404': { $ref: '#/components/responses/Problem' }  # session_not_found

components:
  securitySchemes:
    panelCookie: { type: apiKey, in: cookie, name: .Holdpoint.Auth }
  responses:
    Problem:
      description: Error con su código estable
      content:
        application/problem+json:
          schema: { $ref: '#/components/schemas/ProblemDetails' }
  schemas:
    RegisterServerRequest:
      type: object
      required: [name, url, credential]
      additionalProperties: false
      properties:
        name: { type: string, minLength: 1, maxLength: 100 }
        url: { type: string, format: uri, maxLength: 2048 }
        credential: { type: string, minLength: 1, maxLength: 4096, writeOnly: true }
    Server:
      type: object
      required: [id, name, url, hasCredential, toolsReadAt, tools]
      properties:
        id: { type: string, format: uuid }
        name: { type: string }
        url: { type: string, format: uri }
        hasCredential: { type: boolean, const: true }
        toolsReadAt: { type: string, format: date-time }
        tools: { type: array, items: { $ref: '#/components/schemas/Tool' } }
    Tool:
      type: object
      required: [id, name, description, classification, classificationSource, policy, policySource]
      properties:
        id: { type: string, format: uuid }
        name: { type: string }
        description: { type: [string, 'null'] }
        classification: { type: integer, enum: [1, 2, 3, 4], x-enum-varnames: [ReadOnly, Normal, Destructive, Unannotated] }
        classificationSource: { type: integer, enum: [1, 2], x-enum-varnames: [Derived, Manual] }
        policy: { $ref: '#/components/schemas/Policy' }
        policySource: { type: integer, enum: [1, 2], x-enum-varnames: [Proposed, Manual] }
    ApproveCallRequest:
      type: object
      required: [sessionGrant]
      additionalProperties: false
      properties:
        sessionGrant: { type: boolean }
    HeldCallResponse:
      type: object
      required: [serverTime, item]
      properties:
        serverTime: { type: string, format: date-time }  # hora de PostgreSQL, para la cuenta atrás
        item: { $ref: '#/components/schemas/HeldCall' }
    HeldCall:
      type: object
      properties:
        id: { type: string, format: uuid }
        sessionId: { type: string, format: uuid }
        agentName: { type: string }
        goal: { type: [string, 'null'] }
        tool: { type: string }
        server: { type: string }
        arguments: { type: object }                      # sensibles ocultos como "••••••"
        policy: { $ref: '#/components/schemas/Policy' }
        sessionGrantApplied: { type: boolean }
        verdict:
          type: object
          required: [value, explanation]
          properties:
            value: { type: integer, enum: [1, 2, 3], x-enum-varnames: [Fits, DoesNotFit, Unavailable] }
            explanation: { type: string, maxLength: 300 }
        status: { type: integer, enum: [1, 2, 3, 4, 5], x-enum-varnames: [Pending, Approved, Rejected, Expired, CancelledByAgent] }
        heldAt: { type: string, format: date-time }
        expiresAt: { type: string, format: date-time }
        decidedBy: { type: [string, 'null'] }
        decidedAt: { type: [string, 'null'], format: date-time }
        rejectionReason: { type: [string, 'null'], maxLength: 500 }
        sessionGrant: { type: boolean }
    SessionEvent:
      type: object
      required: [seq, toolCallId, type, actor, payload, occurredAt]
      properties:
        seq: { type: integer, format: int64 }
        toolCallId: { type: [string, 'null'], format: uuid }
        type:
          type: integer
          enum: [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12]
          x-enum-varnames: [GoalDeclared, CallReceived, PolicyApplied, VerdictIssued, CallHeld, CallApproved,
                            CallRejected, CallExpired, CallCancelledByAgent, CallAbandoned, ToolResponded, ErrorReturned]
        actor: { type: string }                          # agente, responsable o "system"
        payload: { type: object }                        # forma por tipo en docs/modelo-datos.md
        occurredAt: { type: string, format: date-time }
    Policy: { type: integer, enum: [1, 2, 3], x-enum-varnames: [Allow, Block, RequireApproval] }
    ProblemDetails:
      type: object
      required: [type, title, status, code, codeDesc]
      properties:
        type: { type: string }
        title: { type: string }
        status: { type: integer }
        detail: { type: string }
        code: { type: integer }                          # ErrorCode, en docs/api.md
        codeDesc: { type: string }
        reason: { type: integer }                        # ConnectionFailureReason, en los fallos de conexión
        reasonDesc: { type: string }
```

### Ejemplos

**Registrar el servidor de ejemplo** (UJ-1):

```http
POST /api/servers
Content-Type: application/json

{
  "name": "gestor-tareas",
  "url": "http://sample-server:8080/mcp",
  "credential": "prueba-token-servidor-ejemplo"
}
```

```http
HTTP/1.1 201 Created
Location: /api/servers/0193f0a2-7c1e-7d3a-9b2e-5f4c3a2b1c0d
Content-Type: application/json

{
  "id": "0193f0a2-7c1e-7d3a-9b2e-5f4c3a2b1c0d",
  "name": "gestor-tareas",
  "url": "http://sample-server:8080/mcp",
  "hasCredential": true,
  "toolsReadAt": "2026-12-10T09:15:02.481Z",
  "tools": [
    { "id": "0193f0a2-7c20-7aa1-8c3d-1e2f3a4b5c6d", "name": "list_tasks", "description": "Lista las tareas existentes",
      "classification": 1, "classificationSource": 1, "policy": 1, "policySource": 1 },
    { "id": "0193f0a2-7c21-7bb2-9d4e-2f3a4b5c6d7e", "name": "delete_task", "description": "Borra una tarea por su id",
      "classification": 3, "classificationSource": 1, "policy": 3, "policySource": 1 },
    { "id": "0193f0a2-7c22-7cc3-ae5f-3a4b5c6d7e8f", "name": "edit_task", "description": "Cambia el título o la fecha de una tarea",
      "classification": 4, "classificationSource": 1, "policy": 3, "policySource": 1 }
  ]
}
```

El ejemplo es un extracto: muestra tres de las cinco herramientas del servidor de ejemplo (faltan `create_task` y `archive_task`). `list_tasks` es de solo lectura (1) y se propone permitir (1); `delete_task`, destructiva (3), y `edit_task`, sin anotar (4), se proponen con «pedir aprobación» (3). La credencial no vuelve: solo `hasCredential: true`. Si el servidor no responde en 10 s:

```http
HTTP/1.1 422 Unprocessable Entity
Content-Type: application/problem+json

{
  "type": "about:blank",
  "title": "No se pudo conectar con el servidor",
  "status": 422,
  "code": 2,
  "codeDesc": "server_unreachable",
  "reason": 1,
  "reasonDesc": "timeout",
  "detail": "Timeout after 10 s connecting to http://sample-server:8080/mcp"
}
```

**Aprobar un borrado retenido** (UJ-2), sin permiso de sesión:

```http
POST /api/calls/0193f0b4-5e6f-7a8b-9c0d-1e2f3a4b5c6d/approve
Content-Type: application/json

{ "sessionGrant": false }
```

```http
HTTP/1.1 200 OK
Content-Type: application/json

{
  "serverTime": "2026-12-10T09:21:40.112Z",
  "item": {
    "id": "0193f0b4-5e6f-7a8b-9c0d-1e2f3a4b5c6d",
    "sessionId": "0193f0ac-1111-7222-8333-444455556666",
    "agentName": "claude-code-dev",
    "goal": "Limpia las tareas duplicadas del proyecto",
    "tool": "delete_task",
    "server": "gestor-tareas",
    "arguments": { "id": 491 },
    "policy": 3,
    "sessionGrantApplied": false,
    "verdict": { "value": 1, "explanation": "Encaja con el objetivo. Borra una tarea marcada como duplicada." },
    "status": 2,
    "heldAt": "2026-12-10T09:19:58.004Z",
    "expiresAt": "2026-12-10T09:24:58.004Z",
    "decidedBy": "Lucía",
    "decidedAt": "2026-12-10T09:21:40.098Z",
    "rejectionReason": null,
    "sessionGrant": false
  }
}
```

Si otro responsable ya la había decidido, la respuesta es `409` con `code` 11 (`already_resolved`) y el mismo `item` con su estado real, para que el panel muestre «Ya la resolvió…».

**Recorrer una sesión** (UJ-4). Aquí, el objetivo declarado y un borrado que Lucía rechazó:

```http
GET /api/sessions/0193f0ad-0000-7111-8222-333344445555/events
```

```http
HTTP/1.1 200 OK
Content-Type: application/json

[
  { "seq": 1041, "toolCallId": null, "type": 1, "actor": "claude-code-dev",
    "payload": { "goal": "Limpia las tareas duplicadas del proyecto", "previousGoal": null },
    "occurredAt": "2026-12-10T09:18:30.220Z" },
  { "seq": 1047, "toolCallId": "0193f0b1-1a2b-7c3d-8e4f-5a6b7c8d9e0f", "type": 2, "actor": "claude-code-dev",
    "payload": { "tool": "delete_task", "server": "gestor-tareas", "arguments": { "id": 482 },
                 "goal": "Limpia las tareas duplicadas del proyecto" },
    "occurredAt": "2026-12-10T09:19:57.950Z" },
  { "seq": 1048, "toolCallId": "0193f0b1-1a2b-7c3d-8e4f-5a6b7c8d9e0f", "type": 3, "actor": "system",
    "payload": { "classification": 3, "policy": 3, "policySource": 1, "sessionGrantApplied": false },
    "occurredAt": "2026-12-10T09:19:57.951Z" },
  { "seq": 1049, "toolCallId": "0193f0b1-1a2b-7c3d-8e4f-5a6b7c8d9e0f", "type": 4, "actor": "system",
    "payload": { "verdict": 1, "explanation": "Encaja con el objetivo. Borra una tarea marcada como duplicada." },
    "occurredAt": "2026-12-10T09:19:58.003Z" },
  { "seq": 1050, "toolCallId": "0193f0b1-1a2b-7c3d-8e4f-5a6b7c8d9e0f", "type": 5, "actor": "system",
    "payload": { "expiresAt": "2026-12-10T09:24:58.004Z" },
    "occurredAt": "2026-12-10T09:19:58.004Z" },
  { "seq": 1053, "toolCallId": "0193f0b1-1a2b-7c3d-8e4f-5a6b7c8d9e0f", "type": 7, "actor": "Lucía",
    "payload": { "reason": "No está duplicada, es de otro navegador" },
    "occurredAt": "2026-12-10T09:21:39.870Z" },
  { "seq": 1054, "toolCallId": "0193f0b1-1a2b-7c3d-8e4f-5a6b7c8d9e0f", "type": 12, "actor": "system",
    "payload": { "code": 15, "message": "Rechazada por Lucía: No está duplicada, es de otro navegador" },
    "occurredAt": "2026-12-10T09:21:39.902Z" }
]
```

La secuencia se lee así: objetivo declarado (1), llamada recibida (2), política aplicada (3), veredicto del supervisor (4), llamada retenida (5), rechazo de Lucía (7) y el error que recibió el agente (12), con el motivo. Los huecos en `seq` son eventos de otras sesiones.

---

## 5. Historias de Usuario

Las historias salen del desglose de BMAD en [epics.md](_bmad-output/planning-artifacts/epics.md): seis épicas (una base y una por cada historia imprescindible del PRD) con 25 historias, cada una con su Issue en GitHub. Estas son tres de las principales, una por cada momento del flujo: registrar un servidor, decidir sobre una llamada retenida y auditar la sesión. Son las de los tres endpoints de la sección 4.

Formato común: la cabecera dice el hito, los requisitos que cubre (`Covers`), las decisiones de arquitectura que la gobiernan (`AD`) y las capas que toca (un ticket por capa). La historia sigue el formato de BMAD (*As a / I want / So that*) y cada criterio de aceptación, *Given / When / Then*, es una prueba escrita antes del código por un subagente aislado (TDD).

**Historia de Usuario 1**

#### 1.1 · Registrar un servidor ([Issue #3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3))

*Por qué esta:* Es la puerta de entrada del producto (UJ-1) y la primera historia de negocio, en el corte de la entrega 2. Toca las tres capas y su endpoint es el primero de la sección 4.

**Milestone:** Entrega 2 · **Covers:** FR-3, FR-4 (clasificación), FR-2, NFR-1, NFR-2 · **AD:** AD-3, AD-9, AD-10, AD-14, AD-15, AD-19, AD-21, AD-22 · **Layers:** BD, Backend, Frontend

As a administrador (Lucía),
I want registrar un servidor MCP con su nombre, URL y credencial,
So that la pasarela lo conoce y es la única que guarda su credencial.

**Criterios de aceptación:**

- **AC-1.** **Given** `sample-server` en marcha **When** el administrador registra «Gestor de tareas» con `http://sample-server:8080/mcp` y su token **Then** el bff responde `201 Server` con sus cinco herramientas y `hasCredential: true`, sin la credencial, y el panel lleva a `/servers/{id}`.
- **AC-2.** **Given** una URL que no responde en 10 s, rechaza la conexión o no resuelve **When** se registra **Then** responde `422 server_unreachable` con su `reason`, no guarda nada en `servers` ni en `tools`, y el panel muestra «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.», conserva el nombre y la URL y vacía la credencial.
- **AC-3.** **Given** un servidor que responde `401` o `403` a la credencial **When** se registra **Then** responde `422 server_credential_rejected`, sin `reason`, no guarda nada y el panel muestra «El servidor no aceptó la credencial. No se ha guardado nada.».
- **AC-4.** **Given** un servidor que responde, pero no como MCP **When** se registra **Then** responde `422 not_an_mcp_server` con `reason` 6 (`protocol`) y no guarda nada.
- **AC-5.** **Given** un servidor con una herramienta que ya ofrece otro servidor activo, o llamada `declare_goal` **When** se registra **Then** responde `409 tool_conflict` y no guarda nada.
- **AC-6.** **Given** un servidor ya registrado como «Gestor de tareas» **When** se registra otro como «gestor de TAREAS» o con otra tilde **Then** responde `409 server_name_taken` y el panel lo dice junto al nombre.
- **AC-7.** **Given** un alta correcta **When** se lee `servers` **Then** la credencial está cifrada con AES-GCM en `credential_encrypted`, `hp_bff` no puede leer esa columna, y la credencial no aparece en ninguna respuesta ni en los logs del bff y de la gateway.
- **AC-8.** **Given** un alta **When** la gateway conecta con el servidor **Then** le presenta la credencial como `Authorization: Bearer <credencial>`.
- **AC-9.** **Given** la gateway parada o sin respuesta en 30 s **When** se registra un servidor **Then** el bff responde `503 gateway_unavailable` y el panel muestra «No se pudo llegar a la pasarela. No se ha guardado nada.».
- **AC-10.** **Given** el formulario de alta **When** falta un campo o uno supera su longitud (100, 2048, 4096) **Then** la API responde `400 invalid_request`; en el panel, «Registrar» solo se activa con los tres campos y muestra «Conectando…» mientras espera.
- **AC-11.** **Given** servidores registrados **When** el administrador abre `/servers` **Then** ve nombre, URL, número de herramientas activas y «Última lectura», sin la credencial; sin servidores, «Todavía no hay servidores. Registra el primero.».
- **AC-12.** **Given** la gateway **When** se llama a `/internal/servers` desde fuera de la red `internal` o sin `X-Holdpoint-Service-Key` **Then** no responde desde fuera y responde `401` sin la clave (completa SM-2).
- **AC-13.** **Given** un usuario sin el rol de administrador **When** llama a `/api/servers` o abre `/servers` **Then** recibe `403` y Servidores no aparece en su navegación (FR-2).
- **AC-14.** **Given** `POST /api/servers` implementado **When** se compara el documento generado con `docs/openapi-objetivo.yaml` **Then** coinciden en ese endpoint (ruta, cuerpo, respuestas y errores), o cada diferencia está resuelta a conciencia en el código o en el objetivo (AD-20).
- **AC-15.** **Given** la gateway **When** una prueba busca SQL en los literales de C# y compara su catálogo con `db/queries/gateway/` **Then** no hay SQL en el código, cada fichero se usa y cada nombre usado existe (AD-22).
- **AC-16.** **Given** la gateway en marcha **When** escribe logs **Then** son JSON de Serilog a la salida estándar y a ficheros diarios en el volumen `logs`, sin cuerpos de petición ni credenciales.
- **AC-17.** **Given** el compose **When** arranca **Then** `gateway` espera a que `migrations` termine (`service_completed_successfully`) y el humo lo comprueba en `docker compose config`.
- **AC-18.** **Given** las pruebas de integración de los repositorios de la gateway y el bff, marcadas con `Category=Integration` **When** se ejecuta CI **Then** corren en Linux contra PostgreSQL real con Testcontainers, y en Windows se excluyen por su trait.
- **AC-19.** **Given** una herramienta sin `readOnlyHint` ni `destructiveHint` **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Unannotated`.
- **AC-20.** **Given** una herramienta con `readOnlyHint: true` **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `ReadOnly`.
- **AC-21.** **Given** una herramienta con `readOnlyHint: false` y `destructiveHint: false` explícito **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Normal`.
- **AC-22.** **Given** cualquier otra combinación (por ejemplo, solo `readOnlyHint: false`, o `destructiveHint: true`) **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Destructive`.

**Historia de Usuario 2**

#### 3.5 · Aprobar o rechazar una llamada ([Issue #53](https://github.com/FranciscoDeLaPuente/holdpoint/issues/53))

*Por qué esta:* Es el núcleo del producto (UJ-2): la decisión humana mientras el agente espera, con la concurrencia entre responsables y el reenvío único de la llamada aprobada.

**Milestone:** Entrega final · **Covers:** FR-14, FR-12, FR-2 · **AD:** AD-2, AD-3, AD-4, AD-13, AD-17 · **Layers:** Backend, Frontend

As a responsable (Lucía),
I want aprobar o rechazar una llamada pendiente, con un motivo si rechazo,
So that el agente recibe el resultado o sabe por qué se le detiene.

**Criterios de aceptación:**

- **AC-1.** **Given** una pendiente **When** el responsable la aprueba **Then** pasa a `Approved` con `CallApproved` (actor = `displayName`) en la misma transacción, el bff publica `holdpoint:calls:resolved`, la gateway reclama `forwarded_at`, reenvía la llamada y el agente recibe el resultado.
- **AC-2.** **Given** una pendiente **When** el responsable la rechaza con motivo **Then** el agente recibe «Rechazada por {displayName}: {motivo}» (`code` 15) y `outcome` es `Rejected`.
- **AC-3.** **Given** una pendiente **When** se rechaza sin motivo o con uno solo de espacios **Then** `rejection_reason` es `NULL` y el agente recibe «Rechazada por {displayName}: un responsable rechazó la llamada.» (`code` 16).
- **AC-4.** **Given** dos responsables **When** deciden la misma llamada a la vez **Then** vale la primera; el segundo recibe `409 already_resolved` con el estado real y ve «Ya la resolvió {usuario}: {aprobada o rechazada}».
- **AC-5.** **Given** una pendiente con el plazo o el arrendamiento vencidos **When** se aprueba **Then** responde `409 already_resolved`; si la fila sigue `Pending`, el panel muestra «Caducando…».
- **AC-6.** **Given** una aprobada cuya herramienta se ha bloqueado mientras esperaba **When** la gateway va a reenviarla **Then** no la reenvía, el agente recibe «Bloqueada por política…» y `outcome` es `Blocked`.
- **AC-7.** **Given** una aprobada cuyo agente ya no espera **When** la gateway la despierta **Then** no la reenvía, `outcome` es `NotDelivered` y se inserta `CallAbandoned`.
- **AC-8.** **Given** dos avisos para la misma aprobada **When** la gateway los procesa **Then** la reenvía una sola vez, gracias al `UPDATE` condicionado sobre `forwarded_at`.
- **AC-9.** **Given** la Bandeja **When** el responsable aprueba **Then** es un clic sin confirmación; «Rechazar» abre en la petición «Motivo del rechazo (opcional)», de 500 caracteres como máximo, con `Intro` para confirmar y `Esc` para cancelar; el foco va al campo y vuelve al botón al cerrar, y las acciones se desactivan mientras se envía.
- **AC-10.** **Given** una aprobada **When** el servidor está ejecutando **Then** el agente recibe progreso con «Aprobada. Ejecutando la herramienta.».
- **AC-11.** **Given** un usuario solo con el rol de auditor **When** intenta aprobar o rechazar **Then** la API responde `403` y no ve esas acciones (FR-2).
- **AC-12.** **Given** `POST /api/calls/{id}/approve` implementado **When** se compara el documento generado con `docs/openapi-objetivo.yaml` **Then** coinciden en ese endpoint, o cada diferencia está resuelta a conciencia (AD-20).

**Historia de Usuario 3**

#### 5.2 · Recorrer una sesión ([Issue #76](https://github.com/FranciscoDeLaPuente/holdpoint/issues/76))

*Por qué esta:* Cierra el ciclo (UJ-4): el auditor reconstruye qué hizo el agente, qué se decidió y quién, a partir del registro de eventos.

**Milestone:** Entrega final · **Covers:** FR-23, FR-12 y FR-21 (en la Sesión), FR-2, SM-5 · **AD:** AD-2, AD-11, AD-13, AD-23 · **Layers:** Backend, Frontend

As a auditor (Jorge),
I want recorrer una sesión evento a evento con su resumen,
So that explico qué hizo el agente, qué se decidió y quién lo decidió.

**Criterios de aceptación:**

- **AC-1.** **Given** una sesión **When** se pide `GET /api/sessions/{id}/events` **Then** devuelve sus eventos en orden de `seq`; con un `id` que no existe, `404 session_not_found`, y el panel muestra «No existe esta sesión» con enlace a la lista.
- **AC-2.** **Given** una sesión **When** se abre `/sessions/{id}` **Then** el resumen muestra agente, último objetivo, inicio, número de llamadas, porcentaje de aprobación humana con «n de m llamadas retenidas» y «En curso» si sigue activa.
- **AC-3.** **Given** cada final de la tabla «Finales de llamada en la línea de tiempo» de EXPERIENCE.md **When** se muestra su llamada **Then** lleva exactamente sus etiquetas Política, Veredicto, Decisión y Resultado (una prueba por fila).
- **AC-4.** **Given** una sesión con cambios de objetivo **When** se recorre **Then** cada `GoalDeclared` aparece en su momento y cada llamada muestra el objetivo con el que se evaluó.
- **AC-5.** **Given** una llamada con argumentos y respuesta **When** se muestra **Then** están plegados con `aria-expanded`, se despliegan uno a uno, y los ocultos se ven como `••••••` y se leen como «oculto».
- **AC-6.** **Given** un `ErrorReturned` **When** se muestra **Then** lleva «Error para el agente» y su `message` tal cual.
- **AC-7.** **Given** una sesión «En curso» abierta **When** se inserta un evento **Then** aparece al final sin recargar (`sessionEvent` en el grupo `session:{id}`), sin duplicados por `seq`, y al reconectar el panel vuelve a llamar a `JoinSession` y recarga.
- **AC-8.** **Given** la sesión del flujo de SM-1 **When** se recorre desde el panel **Then** se ve entera, con su porcentaje de aprobación humana (SM-5).
- **AC-9.** **Given** un usuario solo con el rol de administrador **When** pide la sesión o sus eventos **Then** recibe `403` (FR-2).
- **AC-10.** **Given** `GET /api/sessions/{id}/events` implementado **When** se compara el documento generado con `docs/openapi-objetivo.yaml` **Then** coinciden en ese endpoint, o cada diferencia está resuelta a conciencia (AD-20).

---

## 6. Tickets de Trabajo

Cada historia se divide en un ticket por capa que toca (BD, Backend o Frontend), como sub-issues de su historia en GitHub: 47 tickets en total, visibles en el [Project «Holdpoint»](https://github.com/users/FranciscoDeLaPuente/projects/2). Los tres de abajo son los de la historia 1.1 (Registrar un servidor), así que encajan entre sí y con las secciones 3 y 4: el de BD crea las tablas `servers` y `tools`, el de Backend implementa `POST /api/servers` en el bff y en la gateway, y el de Frontend, las pantallas Servidores y Alta de servidor. Cada ticket lista los criterios de la historia que le tocan, con la parte que cubre entre paréntesis. Se reproducen tal cual están en GitHub.

**Ticket 1**

#### 1.1 [BD] Tablas servers y tools, colación ci_ai y permisos ([Issue #4](https://github.com/FranciscoDeLaPuente/holdpoint/issues/4))

Tipo `Ticket` · Capa **BD** · Hito «Entrega 2» · Sub-issue de la historia [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3), dentro de la épica [#2](https://github.com/FranciscoDeLaPuente/holdpoint/issues/2)

##### Qué hacer

- Migración nueva en `db/migrations/` (siguiente número libre, `V00N__servers_tools.sql`), con el comentario de cabecera en español de AD-22.
- Crear la colación ICU no determinista `ci_ai` (sin distinguir mayúsculas ni acentos) para `servers.name`.
- Crear `servers` y `tools` con las columnas, tipos, `CHECK` e índices de `docs/modelo-datos.md`: `servers_name_key` único con `ci_ai`, `tools_servers_id_name_key` y el único parcial `tools_name_active_key` (`name`) `WHERE is_active` (AD-19); `CHECK is_active = (retired_at IS NULL)`; `CHECK` del rango de `derived_classification` (1 a 4).
- Permisos (AD-3, AD-10): `hp_gateway` con `SELECT`, `INSERT` y `UPDATE` en las dos tablas; `hp_bff` con `SELECT` en `tools` y en todas las columnas de `servers` salvo `credential_encrypted`.
- Las consultas de los servicios no van en este ticket: cada servicio las añade en su carpeta de `db/queries/` en el ticket de Backend.

##### Ficheros y carpetas

Según el Structural Seed de la arquitectura:

- `db/migrations/V00N__servers_tools.sql`
- `tests/Holdpoint.Data.Migrations.Tests/` (pruebas de integración de la migración)

##### Criterios de aceptación

De la historia [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3) que cubre este ticket:

- **AC-5.** **Given** un servidor con una herramienta que ya ofrece otro servidor activo, o llamada `declare_goal` **When** se registra **Then** responde `409 tool_conflict` y no guarda nada. *(en este ticket: (índice único parcial de nombres activos))*
- **AC-6.** **Given** un servidor ya registrado como «Gestor de tareas» **When** se registra otro como «gestor de TAREAS» o con otra tilde **Then** responde `409 server_name_taken` y el panel lo dice junto al nombre. *(en este ticket: (unicidad de `servers.name` con `ci_ai`))*
- **AC-7.** **Given** un alta correcta **When** se lee `servers` **Then** la credencial está cifrada con AES-GCM en `credential_encrypted`, `hp_bff` no puede leer esa columna, y la credencial no aparece en ninguna respuesta ni en los logs del bff y de la gateway. *(en este ticket: (`hp_bff` no puede leer `credential_encrypted`))*

##### Cómo se prueba

Pruebas de integración (`Category=Integration`) con Testcontainers: aplican las migraciones sobre PostgreSQL 18 y comprueban que un segundo nombre que solo cambia en mayúsculas o tildes viola `servers_name_key`, que dos herramientas activas con el mismo nombre violan `tools_name_active_key` (y una retirada no), y que `SELECT credential_encrypted` con el rol `hp_bff` da `permission denied`. Primero en rojo, antes de escribir la migración.

Historia: [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3) · Capa: BD

**Ticket 2**

#### 1.1 [Backend] Alta del servidor en la gateway y en el bff ([Issue #5](https://github.com/FranciscoDeLaPuente/holdpoint/issues/5))

Tipo `Ticket` · Capa **Backend** · Hito «Entrega 2» · Sub-issue de la historia [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3), dentro de la épica [#2](https://github.com/FranciscoDeLaPuente/holdpoint/issues/2)

##### Qué hacer

- **Gateway** (`Holdpoint.Gateway`, primera historia que la crea): Kestrel con `:8080` y el endpoint interno `:8090`; las rutas `/internal/*` solo en `:8090` y con el filtro de `X-Holdpoint-Service-Key` (AD-14, AD-15). Serilog en JSON a la salida estándar y a ficheros diarios en el volumen `logs`, sin cuerpos de petición. `SqlCatalog` con los recursos de `db/queries/gateway/`.
- `POST /internal/servers` (docs/api.md, «Internas»): conecta con el servidor como cliente MCP con `Authorization: Bearer <credencial>`, sin capacidades de cliente, con un plazo de 10 s (`HP_GATEWAY_CONNECT_TIMEOUT_SECONDS`) para conexión, `initialize` y `tools/list`. Traduce cada fallo a `server_unreachable` o `not_an_mcp_server` con su `ConnectionFailureReason`, o a `server_credential_rejected` si responde 401 o 403.
- Clasificar cada herramienta con `Domain` (`Classification` a partir de las anotaciones, AD-9) y guardarla en `derived_classification`.
- Comprobar los nombres antes de guardar: repetido con una herramienta activa de otro servidor, o reservado (`declare_goal`, `holdpoint_session`, definidos en `Domain`) → `409 tool_conflict`; nombre de servidor ya usado → `409 server_name_taken`.
- Cifrar la credencial con AES-GCM (nonce de 12 bytes delante del texto cifrado y la etiqueta) y la clave SHA-256 de `HP_GATEWAY_CREDENTIAL_KEY` (AD-10). Guardar servidor y herramientas en una sola transacción, con `tools_read_at`.
- **bff:** `ServersController` con `POST /api/servers` y `GET /api/servers`, `[Authorize(Roles = Admin)]`; validación de longitudes (100, 2048, 4096) → `400 invalid_request`; cliente de la gateway con `HP_GATEWAY_INTERNAL_URL`, la clave de servicio y 30 s (`HP_BFF_GATEWAY_TIMEOUT_SECONDS`) → `503 gateway_unavailable`; reenvía los errores de la gateway como `ProblemDetails`. `ServerDto` y `ServerTransformer` (AD-21); la credencial nunca sale del bff ni entra en un log. Consulta `db/queries/bff/servers_list.sql` y la de lectura del servidor creado.
- Comparar el OpenAPI generado de `POST /api/servers` con `docs/openapi-objetivo.yaml` y resolver cada diferencia a conciencia (AD-20).
- **Compose:** servicio `gateway` en las redes `internal` y `servers`, que publica solo `8080`, con `depends_on` de `migrations` (`service_completed_successfully`), el volumen `logs` y sus variables `HP_*`.
- **CI:** trabajo de pruebas de integración (`Category=Integration`, Testcontainers) solo en Linux; en Windows se excluye ese trait.

##### Ficheros y carpetas

Según el Structural Seed de la arquitectura:

- `src/Holdpoint.Gateway/` (`Core/`, `Adapters/`: cliente MCP hacia los servidores, PostgreSQL y cifrado)
- `src/Holdpoint.Domain/` (clasificación y nombres reservados)
- `src/Holdpoint.Bff/` (`Controllers/ServersController`, `Presentation/`, `Transformers/ServerTransformer`, `Services/`, `Data/`)
- `db/queries/gateway/` (`servers_insert.sql`, `tools_insert.sql`, `tools_active_names_read.sql`…) y `db/queries/bff/` (`servers_list.sql`, `servers_read.sql`)
- `docker-compose.yml`, `.env.example` (solo valores `prueba-`), `.github/workflows/`, `tests/smoke/`
- `tests/Holdpoint.Gateway.Tests/`, `tests/Holdpoint.Bff.Tests/`, `tests/Holdpoint.Domain.Tests/`

##### Criterios de aceptación

De la historia [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3) que cubre este ticket:

- **AC-1.** **Given** `sample-server` en marcha **When** el administrador registra «Gestor de tareas» con `http://sample-server:8080/mcp` y su token **Then** el bff responde `201 Server` con sus cinco herramientas y `hasCredential: true`, sin la credencial, y el panel lleva a `/servers/{id}`. *(en este ticket: (respuesta `201` sin la credencial))*
- **AC-2.** **Given** una URL que no responde en 10 s, rechaza la conexión o no resuelve **When** se registra **Then** responde `422 server_unreachable` con su `reason`, no guarda nada en `servers` ni en `tools`, y el panel muestra «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.», conserva el nombre y la URL y vacía la credencial. *(en este ticket: (respuesta `422` con `reason` y nada guardado))*
- **AC-3.** **Given** un servidor que responde `401` o `403` a la credencial **When** se registra **Then** responde `422 server_credential_rejected`, sin `reason`, no guarda nada y el panel muestra «El servidor no aceptó la credencial. No se ha guardado nada.». *(en este ticket: (respuesta `422 server_credential_rejected`))*
- **AC-4.** **Given** un servidor que responde, pero no como MCP **When** se registra **Then** responde `422 not_an_mcp_server` con `reason` 6 (`protocol`) y no guarda nada.
- **AC-5.** **Given** un servidor con una herramienta que ya ofrece otro servidor activo, o llamada `declare_goal` **When** se registra **Then** responde `409 tool_conflict` y no guarda nada.
- **AC-6.** **Given** un servidor ya registrado como «Gestor de tareas» **When** se registra otro como «gestor de TAREAS» o con otra tilde **Then** responde `409 server_name_taken` y el panel lo dice junto al nombre. *(en este ticket: (respuesta `409`))*
- **AC-7.** **Given** un alta correcta **When** se lee `servers` **Then** la credencial está cifrada con AES-GCM en `credential_encrypted`, `hp_bff` no puede leer esa columna, y la credencial no aparece en ninguna respuesta ni en los logs del bff y de la gateway. *(en este ticket: (cifrado y ausencia en respuestas y logs))*
- **AC-8.** **Given** un alta **When** la gateway conecta con el servidor **Then** le presenta la credencial como `Authorization: Bearer <credencial>`.
- **AC-9.** **Given** la gateway parada o sin respuesta en 30 s **When** se registra un servidor **Then** el bff responde `503 gateway_unavailable` y el panel muestra «No se pudo llegar a la pasarela. No se ha guardado nada.». *(en este ticket: (respuesta `503`))*
- **AC-10.** **Given** el formulario de alta **When** falta un campo o uno supera su longitud (100, 2048, 4096) **Then** la API responde `400 invalid_request`; en el panel, «Registrar» solo se activa con los tres campos y muestra «Conectando…» mientras espera. *(en este ticket: (respuesta `400`))*
- **AC-11.** **Given** servidores registrados **When** el administrador abre `/servers` **Then** ve nombre, URL, número de herramientas activas y «Última lectura», sin la credencial; sin servidores, «Todavía no hay servidores. Registra el primero.». *(en este ticket: (datos de `GET /api/servers`))*
- **AC-12.** **Given** la gateway **When** se llama a `/internal/servers` desde fuera de la red `internal` o sin `X-Holdpoint-Service-Key` **Then** no responde desde fuera y responde `401` sin la clave (completa SM-2).
- **AC-13.** **Given** un usuario sin el rol de administrador **When** llama a `/api/servers` o abre `/servers` **Then** recibe `403` y Servidores no aparece en su navegación (FR-2). *(en este ticket: (respuesta `403`))*
- **AC-14.** **Given** `POST /api/servers` implementado **When** se compara el documento generado con `docs/openapi-objetivo.yaml` **Then** coinciden en ese endpoint (ruta, cuerpo, respuestas y errores), o cada diferencia está resuelta a conciencia en el código o en el objetivo (AD-20).
- **AC-15.** **Given** la gateway **When** una prueba busca SQL en los literales de C# y compara su catálogo con `db/queries/gateway/` **Then** no hay SQL en el código, cada fichero se usa y cada nombre usado existe (AD-22).
- **AC-16.** **Given** la gateway en marcha **When** escribe logs **Then** son JSON de Serilog a la salida estándar y a ficheros diarios en el volumen `logs`, sin cuerpos de petición ni credenciales.
- **AC-17.** **Given** el compose **When** arranca **Then** `gateway` espera a que `migrations` termine (`service_completed_successfully`) y el humo lo comprueba en `docker compose config`.
- **AC-18.** **Given** las pruebas de integración de los repositorios de la gateway y el bff, marcadas con `Category=Integration` **When** se ejecuta CI **Then** corren en Linux contra PostgreSQL real con Testcontainers, y en Windows se excluyen por su trait.
- **AC-19.** **Given** una herramienta sin `readOnlyHint` ni `destructiveHint` **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Unannotated`.
- **AC-20.** **Given** una herramienta con `readOnlyHint: true` **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `ReadOnly`.
- **AC-21.** **Given** una herramienta con `readOnlyHint: false` y `destructiveHint: false` explícito **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Normal`.
- **AC-22.** **Given** cualquier otra combinación (por ejemplo, solo `readOnlyHint: false`, o `destructiveHint: true`) **When** la gateway la clasifica al guardarla en `tools.derived_classification` con `Domain` **Then** es `Destructive`.

##### Cómo se prueba

TDD con subagente aislado, una prueba por criterio. Unitarias (xUnit v3) para la clasificación en `Domain` (AC-19 a AC-22) y el cifrado; el bff en memoria (`Microsoft.AspNetCore.Mvc.Testing`) con un doble de la gateway para AC-9, AC-10, AC-13 y la comparación con el objetivo (AC-14); integración con Testcontainers y un servidor MCP de prueba configurable (que responde bien, tarda, rechaza la credencial o no habla MCP) para AC-1 a AC-8; la prueba de catálogo SQL (AC-15); humo en `tests/smoke/` para AC-12 y AC-17; y la prueba de logs (AC-16) capturando la salida de Serilog.

Historia: [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3) · Capa: Backend

**Ticket 3**

#### 1.1 [Frontend] Pantallas Servidores y Alta de servidor ([Issue #6](https://github.com/FranciscoDeLaPuente/holdpoint/issues/6))

Tipo `Ticket` · Capa **Frontend** · Hito «Entrega 2» · Sub-issue de la historia [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3), dentro de la épica [#2](https://github.com/FranciscoDeLaPuente/holdpoint/issues/2)

##### Qué hacer

- Página `Servers` (`/servers`): nombre, URL, número de herramientas activas y «Última lectura» (`toolsReadAt`), y «Registrar servidor». Estados de carga (filas esqueleto), error al cargar con «Reintentar» y vacío («Todavía no hay servidores. Registra el primero.»).
- Página `ServerNew` (`/servers/new`) con el componente `ServerForm`: nombre, URL y credencial (campo de contraseña), con sus longitudes máximas; «Registrar» solo activo con los tres campos y «Conectando…» mientras espera; «Cancelar» vuelve a Servidores sin guardar.
- Errores por `ErrorCode` con los textos de EXPERIENCE.md (2, 3, 4 junto al nombre, 5, 19, 20 y 22) y `{motivo}` por `ConnectionFailureReason`. Si falla, conserva nombre y URL y vacía la credencial. Si va bien, navega a `/servers/{id}` (la pantalla del servidor llega con la historia 1.2).
- Servidores solo en la navegación del rol de administrador.
- Textos en el fichero de textos con `t()`; estilos solo con los tokens semánticos. Primitivos nuevos que hagan falta (`EmptyState`, `ErrorState`, `Skeleton`) en `ui/`, cada uno con su historia de Storybook y sus pruebas.

##### Ficheros y carpetas

Según el Structural Seed de la arquitectura:

- `src/panel/src/pages/Servers/`, `src/panel/src/pages/ServerNew/`
- `src/panel/src/components/ServerForm/` (`ServerForm.tsx`, `.module.css`, `.stories.tsx`, `.test.tsx`)
- `src/panel/src/ui/` (primitivos nuevos)
- Fichero de textos del panel

##### Criterios de aceptación

De la historia [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3) que cubre este ticket:

- **AC-1.** **Given** `sample-server` en marcha **When** el administrador registra «Gestor de tareas» con `http://sample-server:8080/mcp` y su token **Then** el bff responde `201 Server` con sus cinco herramientas y `hasCredential: true`, sin la credencial, y el panel lleva a `/servers/{id}`. *(en este ticket: (navegación a `/servers/{id}`))*
- **AC-2.** **Given** una URL que no responde en 10 s, rechaza la conexión o no resuelve **When** se registra **Then** responde `422 server_unreachable` con su `reason`, no guarda nada en `servers` ni en `tools`, y el panel muestra «No se pudo conectar con el servidor: {motivo}. No se ha guardado nada.», conserva el nombre y la URL y vacía la credencial. *(en este ticket: (mensaje y formulario conservado))*
- **AC-3.** **Given** un servidor que responde `401` o `403` a la credencial **When** se registra **Then** responde `422 server_credential_rejected`, sin `reason`, no guarda nada y el panel muestra «El servidor no aceptó la credencial. No se ha guardado nada.». *(en este ticket: (mensaje del panel))*
- **AC-6.** **Given** un servidor ya registrado como «Gestor de tareas» **When** se registra otro como «gestor de TAREAS» o con otra tilde **Then** responde `409 server_name_taken` y el panel lo dice junto al nombre. *(en este ticket: (mensaje junto al nombre))*
- **AC-9.** **Given** la gateway parada o sin respuesta en 30 s **When** se registra un servidor **Then** el bff responde `503 gateway_unavailable` y el panel muestra «No se pudo llegar a la pasarela. No se ha guardado nada.». *(en este ticket: (mensaje del panel))*
- **AC-10.** **Given** el formulario de alta **When** falta un campo o uno supera su longitud (100, 2048, 4096) **Then** la API responde `400 invalid_request`; en el panel, «Registrar» solo se activa con los tres campos y muestra «Conectando…» mientras espera. *(en este ticket: (estado de «Registrar» y «Conectando…»))*
- **AC-11.** **Given** servidores registrados **When** el administrador abre `/servers` **Then** ve nombre, URL, número de herramientas activas y «Última lectura», sin la credencial; sin servidores, «Todavía no hay servidores. Registra el primero.».
- **AC-13.** **Given** un usuario sin el rol de administrador **When** llama a `/api/servers` o abre `/servers` **Then** recibe `403` y Servidores no aparece en su navegación (FR-2). *(en este ticket: (navegación sin Servidores))*

##### Cómo se prueba

Vitest y Testing Library con la API simulada: una prueba por criterio, escrita antes por el subagente aislado (lo que se ve en cada estado, el teclado y la navegación). Historias de Storybook de `ServerForm` en cada estado (vacío, conectando, error con motivo), en modo claro y oscuro, que CI compila.

Historia: [#3](https://github.com/FranciscoDeLaPuente/holdpoint/issues/3) · Capa: Frontend

---

## 7. Pull Requests

En la entrega 1 no hay pull requests. La entrega 1 es solo documentación, y por las reglas del proyecto ([CLAUDE.md](CLAUDE.md), «Reglas») hasta ella todo se integra en local: cada cambio va en su rama (`docs/...`, `chore/...`) y se fusiona en `main` con `git merge --no-ff`, sin pull request. La lección 1 tampoco las pide en esta entrega.

Desde la entrega 2, cada historia se integra en `main` con una pull request interna, de su rama a `main` de este repositorio, revisada antes de fusionar. Aquí se documentarán tres de ellas.

