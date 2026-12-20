#!/usr/bin/env bash
# AC-1 (historia 0.7): deploy/claude-code/.mcp.json es JSON válido con un único servidor, que apunta
# a http://localhost:8080/mcp con "type": "http", con la cabecera `Bearer ${HP_AGENT_TOKEN}` y sin
# ningún token escrito. Siempre comprueba además que rechaza copias rotas (filas de la matriz).
set -euo pipefail
raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
real="$raiz/deploy/claude-code/.mcp.json"

# Devuelve 0 si el fichero cumple AC-1; si no, 1 con el motivo en la salida de error.
comprobar() {
  local f="$1"
  jq -e . "$f" >/dev/null 2>&1 || { echo "no es JSON válido" >&2; return 1; }
  jq -e '(.mcpServers | type == "object") and ((.mcpServers | keys) == ["holdpoint"])' "$f" >/dev/null \
    || { echo "no hay exactamente un servidor llamado holdpoint" >&2; return 1; }
  jq -e '(.mcpServers.holdpoint | keys) == ["headers","type","url"] and (.mcpServers.holdpoint.headers | keys) == ["Authorization"]' "$f" >/dev/null \
    || { echo "claves del servidor o de headers no permitidas" >&2; return 1; }
  jq -e '.mcpServers | to_entries[0].value | .type == "http" and .url == "http://localhost:8080/mcp"' "$f" >/dev/null \
    || { echo "el servidor no es http hacia http://localhost:8080/mcp" >&2; return 1; }
  jq -e '.mcpServers | to_entries[0].value.headers.Authorization == "Bearer ${HP_AGENT_TOKEN}"' "$f" >/dev/null \
    || { echo "la cabecera no es Bearer \${HP_AGENT_TOKEN}" >&2; return 1; }
  # Ninguna otra aparición de «Bearer» ni valores con aspecto de token escrito.
  [ "$(grep -o 'Bearer' "$f" | wc -l)" -eq 1 ] || { echo "hay más de un Bearer" >&2; return 1; }
  ! grep -Eq 'prueba-|[A-Za-z0-9]{32,}' "$f" || { echo "hay un token escrito" >&2; return 1; }
}

[ -f "$real" ] || { echo "FALLO: no existe deploy/claude-code/.mcp.json"; exit 1; }

{
  tmp="$(mktemp -d)"; trap 'rm -rf "$tmp"' EXIT
  # Cada copia rota debe ser rechazada.
  jq '.mcpServers[].headers.Authorization = "Bearer prueba-agente-1"' "$real" > "$tmp/token_escrito.json"
  jq '.mcpServers.otro = .mcpServers[(.mcpServers | keys[0])]' "$real" > "$tmp/segundo_servidor.json"
  echo '{ esto no es json' > "$tmp/roto.json"
  jq '.mcpServers[].url = "http://localhost:9999/mcp"' "$real" > "$tmp/otra_url.json"
  jq '.mcpServers[].type = "sse"' "$real" > "$tmp/otro_tipo.json"
  jq '.mcpServers = {"otro": .mcpServers.holdpoint}' "$real" > "$tmp/otro_nombre.json" 2>/dev/null || true
  jq '.mcpServers.holdpoint.headers["X-Api-Key"] = "abc123"' "$real" > "$tmp/cabecera_extra.json"
  jq '.mcpServers.holdpoint.env = {"K":"abc"}' "$real" > "$tmp/clave_extra.json"
  for c in "$tmp"/*.json; do
    if comprobar "$c" 2>/dev/null; then echo "FALLO: se acepta la copia rota $(basename "$c")"; exit 1; fi
  done
  comprobar "$real" || { echo "FALLO: el fichero real no cumple AC-1"; exit 1; }
  echo "OK autoprueba AC-1"
}

comprobar "$real" || { echo "FALLO: AC-1"; exit 1; }
echo "OK AC-1"
