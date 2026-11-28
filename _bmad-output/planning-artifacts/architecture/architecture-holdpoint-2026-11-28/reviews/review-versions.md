# Revisión de versiones y APIs: ARCHITECTURE-SPINE.md y docs/api.md

- **Fecha:** 28 de noviembre de 2026
- **Alcance:** la sección Stack y las tecnologías y APIs que nombran `ARCHITECTURE-SPINE.md` y `docs/api.md`.
- **Método:** consultas directas a la API de NuGet (índice de versiones, nuspec con sus `targetFramework`, registro con fecha y `listed`/`deprecation`), al registro de npm (`dist-tags`, `engines`, `peerDependencies`), a Docker Hub, a MCR, a las releases de GitHub y a la documentación oficial. En el caso del SDK de MCP se descargó el `.nupkg` 2.4.0 y se leyó su XML de documentación.

## Veredicto

Todas las versiones del Stack existen, son estables y funcionan con .NET 10. Ninguna fila trae por error un paquete 11.x solo para `net11.0`. Aun así hay un riesgo de diseño serio sin confirmar: `HttpServerSessionMode.Stateful` (AD-6) rechaza la revisión de MCP 2026-07-28, que es la que Claude Code negoció en la prueba de concepto. Además, hay que corregir la fila de Docker Compose, añadir al Stack cinco paquetes o herramientas que faltan y ajustar dos detalles del despliegue: el volumen de PostgreSQL 18 y la persistencia de Redis para Data Protection.

## 1. Tabla Stack, fila a fila

| Fila | Valor en el documento | Estado | Comprobación | Fuente |
| --- | --- | --- | --- | --- |
| .NET (LTS) | 10.0.404 SDK | ✅ Correcto | Último SDK de la rama 10.0 (runtime 10.0.15, publicado el 10-11-2026, parche de seguridad). Soporte LTS activo hasta el 14-11-2028. .NET 11 (11.0.100) es STS | https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json · https://builds.dotnet.microsoft.com/dotnet/release-metadata/releases-index.json |
| ModelContextProtocol.AspNetCore | 2.4.0 | ✅ Versión correcta / ⚠️ ver §2.1 | Última estable (07-11-2026), destinos `net8.0`, `net9.0` y `net10.0`. Incluye el arreglo de seguridad de sesiones con estado autenticadas de la 2.3.1 | https://www.nuget.org/packages/ModelContextProtocol.AspNetCore/2.4.0 · https://github.com/modelcontextprotocol/csharp-sdk/releases/tag/v2.4.0 · https://github.com/modelcontextprotocol/csharp-sdk/releases/tag/v2.3.1 |
| Npgsql.EntityFrameworkCore.PostgreSQL | 10.0.4 | ✅ Correcto | Destino `net10.0` y depende de EF Core `[10.0.15, 11.0.0)`. La **11.0.0** (publicada el mismo día, 20-11-2026) **solo tiene destino `net11.0`**: no hay que subir | https://www.nuget.org/packages/Npgsql.EntityFrameworkCore.PostgreSQL/10.0.4 · https://api.nuget.org/v3-flatcontainer/npgsql.entityframeworkcore.postgresql/11.0.0/npgsql.entityframeworkcore.postgresql.nuspec |
| Microsoft.AspNetCore.SignalR.StackExchangeRedis | 10.0.15 | ✅ Correcto | Destino `net10.0`, alineado con el runtime 10.0.15. La 11.0.0 solo tiene destino `net11.0` | https://www.nuget.org/packages/Microsoft.AspNetCore.SignalR.StackExchangeRedis/10.0.15 · https://api.nuget.org/v3-flatcontainer/microsoft.aspnetcore.signalr.stackexchangeredis/11.0.0/microsoft.aspnetcore.signalr.stackexchangeredis.nuspec |
| OllamaSharp | 5.5.2 | ✅ Correcto | Última estable (05-11-2026), con destino `net10.0`. Depende de Microsoft.Extensions.AI 10.8.0 | https://www.nuget.org/packages/OllamaSharp/5.5.2 · https://github.com/awaescher/OllamaSharp/releases/tag/5.5.2 |
| Serilog.AspNetCore | 10.0.0 | ✅ Correcto (decisión válida) | Estable (28-11-2025), con destino `net10.0`. Existe la **11.0.0** (18-11-2026), que también tiene destino `net10.0`, pero en ese destino arrastra `Microsoft.Extensions.*` **11.0.0**. Para una aplicación .NET 10, la 10.0.0 es la elección coherente: Serilog alinea su versión mayor con la de Microsoft.Extensions | https://www.nuget.org/packages/Serilog.AspNetCore/10.0.0 · https://api.nuget.org/v3-flatcontainer/serilog.extensions.hosting/11.0.0/serilog.extensions.hosting.nuspec |
| Serilog.Sinks.File | 7.0.0 | ✅ Correcto | Última estable (28-04-2025). Las 7.0.1 y 8.0.0 solo existen como `-dev`. Destinos `net8.0` y `netstandard2.0`, válidos en net10. Ya llega como dependencia de Serilog.AspNetCore 10.0.0, así que la fila es redundante pero inocua | https://www.nuget.org/packages/Serilog.Sinks.File/7.0.0 · https://api.nuget.org/v3-flatcontainer/serilog.aspnetcore/10.0.0/serilog.aspnetcore.nuspec |
| xunit.v3 | 4.0.3 | ✅ Versión correcta / ⚠️ falta configuración (§3) | Última estable (09-11-2026), destino `net8.0` (válido en net10). En 4.x usa **Microsoft Testing Platform v2** por defecto, mediante la dependencia `xunit.v3.mtp-v2`. MTP v1 se eliminó en la 4.0.0 | https://www.nuget.org/packages/xunit.v3/4.0.3 · https://xunit.net/docs/getting-started/v3/microsoft-testing-platform |
| PostgreSQL | 18 | ✅ Correcto / ⚠️ volumen (§2.7) | La etiqueta oficial `postgres:18` existe (18.7, actualizada el 26-11-2026) | https://hub.docker.com/_/postgres/tags?name=18 |
| Redis | 8.12 | ✅ Correcto, muy reciente | 8.12.0 GA publicada el 22-11-2026 en GitHub. La etiqueta `redis:8.12` existe (27-11-2026). Lleva menos de una semana: si da problemas, `8.10` (8.10.3) es la anterior estable | https://github.com/redis/redis/releases/tag/8.12.0 · https://hub.docker.com/_/redis/tags?name=8.12 |
| Ollama | 0.40.19 | ✅ Correcto, muy reciente | Release v0.40.19 en GitHub (26-11-2026). La imagen `ollama/ollama:0.40.19` existe (27-11-2026). Ya hay una `0.40.20-rc0`, que no debe usarse | https://github.com/ollama/ollama/releases/tag/v0.40.19 · https://hub.docker.com/r/ollama/ollama/tags?name=0.40 |
| React | 19.3.1 | ✅ Correcto | `latest` en npm (14-10-2026) | https://www.npmjs.com/package/react/v/19.3.1 |
| Vite | 8.4.0 | ✅ Correcto, muy reciente | `latest` en npm, publicada el **26-11-2026** (hace dos días). Pide Node `^20.19.0 \|\| >=22.12.0` | https://www.npmjs.com/package/vite/v/8.4.0 |
| react-router | 8.5.3 | ✅ Correcto | `latest` (24-11-2026). Peers `react >=19.2.7` (cumple). **Pide Node `>=22.22.0`** (§3) | https://www.npmjs.com/package/react-router/v/8.5.3 |
| @tanstack/react-query | 5.108.4 | ✅ Correcto | `latest` (23-11-2026), peer `react ^18 \|\| ^19` | https://www.npmjs.com/package/@tanstack/react-query/v/5.108.4 |
| @microsoft/signalr | 11.0.0 | ⚠️ Sin confirmar | `latest` en npm (10-11-2026), pero el servidor es ASP.NET Core **10**. Microsoft no documenta compatibilidad cruzada de versiones mayores, aunque el protocolo de hubs no ha cambiado. Existe la **10.0.11**, alineada con el servidor (no se publica en npm cada parche de servidor) | https://www.npmjs.com/package/@microsoft/signalr?activeTab=versions · https://learn.microsoft.com/en-us/aspnet/core/signalr/version-differences |
| Vitest | 5.1.2 | ✅ Correcto | `latest` (25-11-2026), peer `vite ^6.4 \|\| ^7 \|\| ^8`. Pide Node `^22.12.0 \|\| ^24.0.0 \|\| >=26.0.0` | https://www.npmjs.com/package/vitest/v/5.1.2 |
| Docker Compose | v2 | ❌ Desfasado | La versión actual de Docker Compose es la **v5.8.1** (27-11-2026). «v2» queda como nombre histórico del plugin `docker compose`, pero como versión está desfasado. Los perfiles (`profiles:` y `--profile`) funcionan como describe el documento | https://github.com/docker/compose/releases/tag/v5.8.1 · https://docs.docker.com/compose/how-tos/profiles/ |

## 2. APIs y decisiones nombradas

### 2.1 `HttpServerSessionMode.Stateful` (AD-6): ⚠️ existe, pero es un riesgo sin probar

- **Existe en 2.4.0.** El XML de `ModelContextProtocol.AspNetCore.xml` (net10.0) documenta el enumerado `HttpServerSessionMode` con los valores `Stateless`, `Stateful` y `StatefulForInitializeClients`, y la propiedad `HttpServerTransportOptions.SessionMode`. Fuente: https://www.nuget.org/packages/ModelContextProtocol.AspNetCore/2.4.0 (paquete descargado de https://api.nuget.org/v3-flatcontainer/modelcontextprotocol.aspnetcore/2.4.0/modelcontextprotocol.aspnetcore.2.4.0.nupkg).
- **El valor por defecto es `Stateless`** desde la revisión 2026-07-28 (SEP-2567). Con `Stateful`, según el XML, *«Requests using the 2026-07-28 or later protocol revision are refused with a -32022 UnsupportedProtocolVersion error so that a dual-path client downgrades to the initialize handshake»*.
- **La revisión 2026-07-28 de MCP elimina las sesiones y la cabecera `Mcp-Session-Id`** (SEP-2567) y el handshake `initialize` (SEP-2575). Fuente: https://modelcontextprotocol.io/specification/2026-07-28/changelog.
- **Claude Code negocia 2026-07-28 por defecto con servidores HTTP directos** (opción de salida: `MCP_PROTOCOL_NEGOTIATION=legacy`). Fuente: https://github.com/anthropics/claude-code/blob/main/CHANGELOG.md.
- **La prueba de concepto no probó `Stateful`.** `poc/pasarela/Program.cs` usa `.WithHttpTransport()` sin opciones, es decir, `Stateless`, y su README dice que «el protocolo negociado es `2026-07-28`». No hay ninguna prueba de que Claude Code baje a `initialize` al recibir `-32022`. El changelog de Claude Code solo menciona de pasada servidores «left on an older protocol version».
- **Consecuencia.** AD-6 identifica la sesión de Holdpoint con `Mcp-Session-Id`, una cabecera que la revisión actual del protocolo ya no tiene. Si Claude Code no baja de versión, la gateway no aceptará conexiones. Si baja, funciona, pero sobre una revisión en camino de quedar obsoleta.
- **Acción recomendada.** Antes de cerrar la arquitectura, prueba de 15 minutos en `poc/pasarela`: `WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateful)`, y comprobar que Claude Code conecta, recibe `Mcp-Session-Id` y sigue recibiendo `notifications/progress`. Hay que dejar anotada una alternativa: `StatefulForInitializeClients`, o identificar la sesión sin `Mcp-Session-Id`, por ejemplo con un handle propio o con el token del agente más `clientInfo` en `_meta`.
- **Dato adicional que conviene anotar:** `HttpServerTransportOptions.IdleTimeout` vale **2 horas** por defecto y `MaxIdleSessionCount` **10.000**. Una sesión inactiva más de 2 h recibe un 404 y el cliente debe empezar una nueva.
- **Progreso durante la espera (`notifications/progress`, docs/api.md):** sigue en 2026-07-28, en el flujo de respuesta de la propia petición. Fuente: https://modelcontextprotocol.io/specification/2026-07-28/changelog.
- **Camino B (línea 379 del spine):** el paquete `ModelContextProtocol.Extensions.Tasks` 2.4.0 existe (https://www.nuget.org/packages/ModelContextProtocol.Extensions.Tasks/2.4.0) y Claude Code 2.1.304 existe (19-10-2026; hoy van por la 2.1.332, https://www.npmjs.com/package/@anthropic-ai/claude-code). El soporte de MCP tasks aparece en el changelog de Claude Code, pero, como ya dice el documento, sin probar con la pasarela.

### 2.2 `Guid.CreateVersion7()`: ✅ correcto

Está en `System.Guid` desde .NET 9, con las sobrecargas `CreateVersion7()` y `CreateVersion7(DateTimeOffset)`, y se aplica a net-9.0, net-10.0 y net-11.0. Genera UUID v7 según RFC 9562 a partir de `DateTimeOffset.UtcNow`. Fuente: https://learn.microsoft.com/en-us/dotnet/api/system.guid.createversion7.

### 2.3 OllamaSharp como cliente: ✅ correcto

La clase es `OllamaApiClient(Uri)`, con `SelectedModel`. Implementa `IChatClient` de Microsoft.Extensions.AI y admite salida JSON estructurada. Versión 5.5.2 con destino `net10.0`. Fuentes: https://github.com/awaescher/OllamaSharp · https://www.nuget.org/packages/OllamaSharp/5.5.2.

### 2.4 Backplane de Redis para SignalR: ✅ correcto, con un apunte

El paquete es `Microsoft.AspNetCore.SignalR.StackExchangeRedis` 10.0.15 (destino `net10.0`, depende de StackExchange.Redis 2.7.27). La documentación recuerda que, con Redis como backplane, **hacen falta sesiones pegajosas** (*sticky sessions*) entre réplicas de la api, algo que el documento no menciona en AD-15 ni en docs/api.md. Fuentes: https://www.nuget.org/packages/Microsoft.AspNetCore.SignalR.StackExchangeRedis/10.0.15 · https://learn.microsoft.com/en-us/aspnet/core/signalr/version-differences (apartado «Sticky sessions») · https://learn.microsoft.com/en-us/aspnet/core/signalr/redis-backplane.

### 2.5 Data Protection con Redis: ⚠️ falta el paquete y la persistencia

- **Paquete:** `Microsoft.AspNetCore.DataProtection.StackExchangeRedis` **10.0.15** (10-11-2026; destinos `net10.0`, `netstandard2.0` y `net462`). No forma parte del framework compartido y **no está en el Stack**. La 11.0.0 existe, pero hay que usar la 10.0.15 para alinearla con el runtime. Método: `services.AddDataProtection().PersistKeysToStackExchangeRedis(redis, "DataProtection-Keys")`. Fuentes: https://www.nuget.org/packages/Microsoft.AspNetCore.DataProtection.StackExchangeRedis/10.0.15 · https://learn.microsoft.com/en-us/aspnet/core/security/data-protection/implementation/key-storage-providers#redis.
- **Riesgo:** Microsoft advierte que, si Redis no persiste los datos, Data Protection genera claves nuevas e invalida las cookies. El despliegue solo declara los volúmenes `pgdata` y `logs`. La imagen de Redis guarda en `VOLUME /data` cuando la persistencia está activa. Fuentes: la misma página de Microsoft · https://hub.docker.com/_/redis.
- **Opciones:** (a) un volumen con nombre `redisdata` en `/data` con `--save`, o (b) guardar las claves en PostgreSQL con `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 10.0.15, más coherente con «PostgreSQL manda; Redis solo avisa» (AD-2). Fuente: https://www.nuget.org/packages/Microsoft.AspNetCore.DataProtection.EntityFrameworkCore/10.0.15.
- Hay que fijar además `SetApplicationName(...)` con el mismo valor en todas las réplicas (misma página de Microsoft).

### 2.6 Serilog.Sinks.File con rotación y 30 días de retención: ✅ viable, conviene precisarlo

`WriteTo.File(new CompactJsonFormatter(), path, rollingInterval: RollingInterval.Day, retainedFileTimeLimit: TimeSpan.FromDays(30))`. `retainedFileTimeLimit` solo actúa con rotación por tiempo. Por defecto: límite de 1 GB por fichero y 31 ficheros retenidos. `CompactJsonFormatter` viene de `Serilog.Formatting.Compact` 3.0.0, que ya llega como dependencia de Serilog.AspNetCore 10.0.0. Fuentes: https://github.com/serilog/serilog-sinks-file · https://www.nuget.org/packages/Serilog.Formatting.Compact/3.0.0.

### 2.7 Imagen oficial de PostgreSQL 18: ✅ existe, ⚠️ cambia la ruta del volumen

Desde la 18, `PGDATA` depende de la versión (`/var/lib/postgresql/18/docker`) y el `VOLUME` de la imagen pasa a ser `/var/lib/postgresql`. El volumen `pgdata` se monta en **`/var/lib/postgresql`**, no en `/var/lib/postgresql/data` como en la 17 y anteriores. Fuente: https://hub.docker.com/_/postgres.

### 2.8 Imagen de Redis 8.12: ✅ existe

`redis:8.12` (8.12.0, Debian trixie) y `redis:8.12-alpine`. Desde Redis 8.0 la licencia es triple: RSALv2, SSPLv1 o AGPLv3. Para un TFM no supone ningún problema, pero conviene saberlo. Fuentes: https://hub.docker.com/_/redis/tags?name=8.12 · https://hub.docker.com/_/redis.

### 2.9 Perfil de Docker Compose: ✅ correcto

Los servicios con `profiles: [ollama]` solo arrancan con `docker compose --profile ollama up` o con `COMPOSE_PROFILES`. Los servicios sin perfil arrancan siempre. Si un servicio sin perfil tuviera `depends_on: ollama`, fallaría: el `supervisor` no debe declarar esa dependencia. Fuente: https://docs.docker.com/compose/how-tos/profiles/.

### 2.10 Etiqueta de Ollama: ✅ correcto

La imagen es `ollama/ollama:0.40.19` (también existe `0.40.19-rocm`). No hay que usar `latest` ni `0.40.20-rc0`. Fuente: https://hub.docker.com/r/ollama/ollama/tags?name=0.40.

## 3. Paquetes y herramientas que se usarán y faltan en el Stack

| Falta | Versión recomendada | Por qué hace falta | Fuente |
| --- | --- | --- | --- |
| Microsoft.AspNetCore.DataProtection.StackExchangeRedis | 10.0.15 | AD-14: claves de Data Protection en Redis. Alternativa: Microsoft.AspNetCore.DataProtection.EntityFrameworkCore 10.0.15 (§2.5) | https://www.nuget.org/packages/Microsoft.AspNetCore.DataProtection.StackExchangeRedis/10.0.15 |
| StackExchange.Redis | 2.7.27 (la que fijan los paquetes de ASP.NET 10) o la estable actual 3.4.35 (destino `net10.0`) | La gateway publica y escucha los canales `holdpoint:*` (AD-2) sin usar SignalR, así que necesita el cliente directamente | https://www.nuget.org/packages/StackExchange.Redis/3.4.35 |
| Microsoft.EntityFrameworkCore.Design + herramienta `dotnet-ef` | 10.0.15 | AD-12: migraciones de EF Core en `Holdpoint.Data.Migrations` (`dotnet ef migrations add`) | https://www.nuget.org/packages/Microsoft.EntityFrameworkCore.Design/10.0.15 · https://www.nuget.org/packages/dotnet-ef/10.0.15 |
| Ejecución de pruebas | `global.json` con `"test": { "runner": "Microsoft.Testing.Platform" }`, o bien Microsoft.NET.Test.Sdk 18.12.0 + xunit.runner.visualstudio 4.0.1 (VSTest) | xunit.v3 4.x solo trae MTP v2. En el SDK de .NET 10, `dotnet test` necesita una de las dos opciones | https://xunit.net/docs/getting-started/v3/microsoft-testing-platform · https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.12.0 · https://www.nuget.org/packages/xunit.runner.visualstudio/4.0.1 |
| ModelContextProtocol (cliente) | 2.4.0 | La gateway es cliente MCP de los servidores, y `Holdpoint.E2E` usa un agente de guion fijo. Ya llega como dependencia de ModelContextProtocol.AspNetCore; en E2E hay que referenciarlo directamente | https://www.nuget.org/packages/ModelContextProtocol/2.4.0 |
| Node.js (construir el panel) | 24 LTS (24.22.3) o 26 LTS (26.13.1) | react-router 8.5.3 exige Node `>=22.22.0` y Vitest 5 `^22.12 \|\| ^24 \|\| >=26` | https://nodejs.org/dist/index.json · https://www.npmjs.com/package/react-router/v/8.5.3 |
| TypeScript | 7.0.2 (`latest`) | Si el panel se escribe en TypeScript; el documento no lo dice | https://www.npmjs.com/package/typescript |
| @vitejs/plugin-react | 6.3.0 | Plugin de React para Vite 8 (peer `vite ^8.0.0`) | https://www.npmjs.com/package/@vitejs/plugin-react/v/6.3.0 |
| jsdom (o happy-dom) | 31.0.1 | Entorno DOM para Vitest si se prueban componentes | https://www.npmjs.com/package/jsdom |
| Imágenes base | `mcr.microsoft.com/dotnet/sdk:10.0.404`, `mcr.microsoft.com/dotnet/aspnet:10.0.15`, `nginx` (estable 1.31.2) | Los Dockerfile de los servicios y el nginx del panel (AD-15) | https://mcr.microsoft.com/v2/dotnet/aspnet/tags/list · https://hub.docker.com/_/nginx |

## 4. Resumen de lo desfasado o sin confirmar

1. ❌ **Docker Compose «v2»**: la versión actual es la v5.8.1.
2. ⚠️ **`HttpServerSessionMode.Stateful` con Claude Code**: sin probar. Con la revisión 2026-07-28, que es la que negocia Claude Code, el SDK rechaza la petición con `-32022` y no consta que Claude Code baje de versión. AD-6 depende de `Mcp-Session-Id`, que esa revisión elimina.
3. ⚠️ **Data Protection en Redis**: falta el paquete en el Stack y Redis no tiene volumen. Las cookies se invalidan al recrear el contenedor.
4. ⚠️ **Volumen de PostgreSQL 18**: hay que montarlo en `/var/lib/postgresql`.
5. ⚠️ **@microsoft/signalr 11.0.0 con servidor ASP.NET Core 10**: sin compatibilidad documentada. Mejor alinear con la 10.0.11.
6. ⚠️ **Backplane de Redis**: con varias réplicas de la api exige sesiones pegajosas, y el documento no lo dice.
7. ℹ️ **Versiones muy recientes** (correctas, pero con menos de una semana): Vite 8.4.0 (26-11), Redis 8.12 (22-11) y Ollama 0.40.19 (26-11).
8. ℹ️ **Serilog.AspNetCore**: hay una 11.0.0 compatible con net10.0, pero mantener la 10.0.0 es lo correcto con .NET 10.
