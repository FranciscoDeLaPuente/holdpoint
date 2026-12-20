#!/usr/bin/env bash
# AC-2 (historia 0.7): deploy/claude-code/managed-settings.json es JSON válido, solo permite el
# servidor MCP de Holdpoint, y deploy/claude-code/README.md da su ruta en Linux y en Windows.
# Siempre comprueba además que rechaza copias rotas (filas de la matriz).
set -euo pipefail
raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
dir="$raiz/deploy/claude-code"

# Valida el JSON gestionado (primer argumento) y el README (segundo).
comprobar() {
  local f="$1" r="$2"
  jq -e . "$f" >/dev/null 2>&1 || { echo "managed-settings.json no es JSON válido" >&2; return 1; }
  jq -e '.allowManagedMcpServersOnly == true' "$f" >/dev/null \
    || { echo "falta allowManagedMcpServersOnly: true" >&2; return 1; }
  jq -e '(.allowedMcpServers | type == "array") and (.allowedMcpServers | length == 1)
         and (.allowedMcpServers[0].serverUrl == "http://localhost:8080/mcp")' "$f" >/dev/null \
    || { echo "allowedMcpServers no es solo la URL de la pasarela" >&2; return 1; }
  jq -e '(keys - ["allowManagedMcpServersOnly","allowedMcpServers"]) == []' "$f" >/dev/null \
    || { echo "hay más ajustes gestionados que los de MCP" >&2; return 1; }
  [ -f "$r" ] || { echo "no existe el README.md" >&2; return 1; }
  grep -qF '/etc/claude-code/managed-settings.json' "$r" || { echo "el README no da la ruta de Linux" >&2; return 1; }
  grep -qF 'C:\Program Files\ClaudeCode\managed-settings.json' "$r" || { echo "el README no da la ruta de Windows" >&2; return 1; }
}

[ -f "$dir/managed-settings.json" ] || { echo "FALLO: no existe deploy/claude-code/managed-settings.json"; exit 1; }
[ -f "$dir/README.md" ] || { echo "FALLO: no existe deploy/claude-code/README.md"; exit 1; }

{
  tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
  ms="$dir/managed-settings.json"; rd="$dir/README.md"
  rechaza() { # nombre, json, readme
    if comprobar "$2" "$3" 2>/dev/null; then echo "FALLO: se acepta la copia rota $1"; exit 1; fi
  }
  echo '{ esto no es json' > "$tmp/roto.json"
  rechaza json_roto "$tmp/roto.json" "$rd"
  jq '.allowedMcpServers += [{"serverUrl":"http://otro:9000/mcp"}]' "$ms" > "$tmp/otra_url.json"
  rechaza permite_de_mas "$tmp/otra_url.json" "$rd"
  jq 'del(.allowManagedMcpServersOnly)' "$ms" > "$tmp/sin_flag.json"
  rechaza sin_flag "$tmp/sin_flag.json" "$rd"
  jq '.allowManagedMcpServersOnly = false' "$ms" > "$tmp/flag_false.json"
  rechaza flag_false "$tmp/flag_false.json" "$rd"
  jq '.permissions = {"allow":["Bash"]}' "$ms" > "$tmp/mas_ajustes.json"
  rechaza mas_ajustes "$tmp/mas_ajustes.json" "$rd"
  grep -vF '/etc/claude-code/managed-settings.json' "$rd" > "$tmp/sin_linux.md" || true
  rechaza sin_ruta_linux "$ms" "$tmp/sin_linux.md"
  grep -vF 'C:\Program Files\ClaudeCode\managed-settings.json' "$rd" > "$tmp/sin_windows.md" || true
  rechaza sin_ruta_windows "$ms" "$tmp/sin_windows.md"
  comprobar "$ms" "$rd" || { echo "FALLO: los ficheros reales no cumplen AC-2"; exit 1; }
  echo "OK autoprueba AC-2"
}

comprobar "$dir/managed-settings.json" "$dir/README.md" || { echo "FALLO: AC-2"; exit 1; }
echo "OK AC-2"
