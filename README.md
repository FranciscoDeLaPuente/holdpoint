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

### **0.2. Nombre del proyecto:**

### **0.3. Descripción breve del proyecto:**

### **0.4. URL del proyecto:**

> Puede ser pública o privada, en cuyo caso deberás compartir los accesos de manera segura. Puedes enviarlos a [alvaro@lidr.co](mailto:alvaro@lidr.co) usando algún servicio como [onetimesecret](https://onetimesecret.com/).

### 0.5. URL o archivo comprimido del repositorio

> Puedes tenerlo alojado en público o en privado, en cuyo caso deberás compartir los accesos de manera segura. Puedes enviarlos a [alvaro@lidr.co](mailto:alvaro@lidr.co) usando algún servicio como [onetimesecret](https://onetimesecret.com/). También puedes compartir por correo un archivo zip con el contenido


---

## 1. Descripción general del producto

> Describe en detalle los siguientes aspectos del producto:

### **1.1. Objetivo:**

> Propósito del producto. Qué valor aporta, qué soluciona, y para quién.

### **1.2. Características y funcionalidades principales:**

> Enumera y describe las características y funcionalidades específicas que tiene el producto para satisfacer las necesidades identificadas.

### **1.3. Diseño y experiencia de usuario:**

> Proporciona imágenes y/o videotutorial mostrando la experiencia del usuario desde que aterriza en la aplicación, pasando por todas las funcionalidades principales.

### **1.4. Instrucciones de instalación:**
> Documenta de manera precisa las instrucciones para instalar y poner en marcha el proyecto en local (librerías, backend, frontend, servidor, base de datos, migraciones y semillas de datos, etc.)

El arranque del sistema con Docker Compose llega con el código, en la entrega 2. Mientras tanto, para trabajar en el repositorio hay que preparar dos cosas después de clonarlo.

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

Los secretos solo viven en `.env`, que no se sube al repositorio. Cuando haya código (entrega 2), la copia `cp .env.example .env` la hace una persona: Claude Code no lee ni escribe `.env`. En el repositorio solo hay un `.env.example` con valores de prueba. Si gitleaks da un falso positivo, se marca con un comentario `gitleaks:allow` en esa línea. Si el falso positivo está en un fichero generado, o es un valor de prueba con el prefijo `prueba-`, se excluye en `.gitleaks.toml` explicando el motivo.

**Si trabajas con Claude Code**, la configuración del proyecto (`.claude/settings.json`) ya impide que lea o edite `.env`, `*.pem` y `*.key`, y sus hooks aplican las mismas convenciones de ramas y commits.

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

