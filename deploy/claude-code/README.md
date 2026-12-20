# Configuración de ejemplo de Claude Code

Ficheros para poner Claude Code detrás de Holdpoint:

| Fichero | Para qué sirve |
| --- | --- |
| `.mcp.json` | Apunta el agente a la pasarela (`http://localhost:8080/mcp`). El token llega por `${HP_AGENT_TOKEN}`, nunca se escribe en el fichero |
| `managed-settings.json` | Ajuste gestionado que solo permite el servidor MCP de Holdpoint e impide usar otros |
| `CLAUDE.md` | Instrucción para que el modelo declare su objetivo con `declare_goal` y pase el identificador en cada llamada |

## Aviso: no los uses desde este repositorio

Claude Code carga el `CLAUDE.md` de una carpeta cuando trabaja con ficheros de ella. Dentro de este repositorio, la instrucción de `declare_goal` llegaría a las sesiones de desarrollo de Holdpoint. Por eso estos ficheros se usan **copiados fuera**.

## Pasos

1. Copia `.mcp.json` y `CLAUDE.md` a una carpeta de trabajo del agente **fuera de este repositorio y fuera de `/tmp/claude-*`** (en esa ruta Claude Code no carga el `CLAUDE.md`).
2. Exporta el token del agente, con el mismo valor que `HP_AGENTS__0__TOKEN` del fichero de entorno, en la shell desde la que abres Claude Code:

   ```sh
   export HP_AGENT_TOKEN=<token del agente>
   ```

3. Instala `managed-settings.json` en la ruta de tu sistema (hacen falta permisos de administrador). **Aviso:** se aplica a todas las sesiones de Claude Code de esa máquina y de todos sus usuarios, también las de desarrollo, y bloquea cualquier otro servidor MCP. Se deshace borrando el fichero:

   | Sistema | Ruta |
   | --- | --- |
   | Linux y WSL | `/etc/claude-code/managed-settings.json` |
   | Windows | `C:\Program Files\ClaudeCode\managed-settings.json` |

4. Arranca el sistema (`docker compose up`) y abre Claude Code en la carpeta de trabajo.
   La URL de `.mcp.json` y la `serverUrl` de `managed-settings.json` deben coincidir carácter a carácter: por ejemplo, `127.0.0.1` en lugar de `localhost` bloquea la pasarela.
5. Escribe `/memory` y comprueba que aparece el `CLAUDE.md` copiado. Si no aparece, el modelo no declarará su objetivo.
6. La primera vez, Claude Code pide aprobar el servidor `holdpoint` del `.mcp.json`: acéptalo. Escribe `/mcp` y comprueba que aparece conectado. Sin `HP_AGENT_TOKEN` exportado, la conexión falla.
