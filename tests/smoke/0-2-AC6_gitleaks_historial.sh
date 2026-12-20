#!/usr/bin/env bash
# AC-6 (historia 0.2): gitleaks con .gitleaks.toml falla con un token con forma real, pasa con
# solo `prueba-token-agente-dev`, y el workflow lo ejecuta sobre todo el historial.
# El token falso se genera al ejecutar: no hay ningún secreto literal en el repositorio.
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
config="$raiz/.gitleaks.toml"
wf="$raiz/.github/workflows/ci.yml"

command -v gitleaks >/dev/null || { echo "FALLO: gitleaks no está instalado"; exit 1; }

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

nuevo_repo() {
  local dir="$1"
  mkdir -p "$dir"
  git -C "$dir" init -q
  git -C "$dir" config user.name prueba
  git -C "$dir" config user.email prueba@example.com
  git -C "$dir" config commit.gpgsign false
}

codigo_fuga=42   # código propio: distingue «hay fuga» de un fallo de configuración o de flags

# Valor aleatorio sin cerrar tuberías antes de tiempo (compatible con pipefail).
aleatorio() {
  local n="$1" alfabeto="$2" crudo salida="" i b
  crudo="$(od -An -N 4096 -tx1 -v /dev/urandom | tr -d ' \n')"
  for ((i = 0; ${#salida} < n; i += 2)); do
    b=$((16#${crudo:i:2}))
    salida+="${alfabeto:$((b % ${#alfabeto})):1}"
  done
  printf '%s' "$salida"
}

# Confirma un repositorio con un fichero y devuelve el código de gitleaks.
escanear() {
  local dir="$1" fichero="$2" contenido="$3" codigo=0
  nuevo_repo "$dir"
  printf '%s\n' "$contenido" > "$dir/$fichero"
  git -C "$dir" add .
  git -C "$dir" commit -qm "test: añade un fichero de prueba"
  gitleaks git "$dir" --config "$config" --redact --no-banner --exit-code "$codigo_fuga" >/dev/null 2>&1 || codigo=$?
  echo "$codigo"
}

alfa36='abcdefghijklmnopqrstuvwxyz0123456789'
alnum='ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789'

# 1. Token con forma real (PAT de GitHub: ghp_ + 36 caracteres aleatorios) -> falla con el código propio.
token="ghp_$(aleatorio 36 "$alnum")"
[ "$(escanear "$tmp/con-secreto" config.env "GITHUB_TOKEN=$token")" = "$codigo_fuga" ] \
  || { echo "FALLO: gitleaks no detectó el token con forma real (código distinto de $codigo_fuga)"; exit 1; }

# 2. Valores de prueba -> pasan; el mismo valor aleatorio sin el prefijo prueba- falla.
[ "$(escanear "$tmp/prueba-fijo" .env.example "HP_AGENT_TOKEN=prueba-token-agente-dev")" = "0" ] \
  || { echo "FALLO: gitleaks marcó prueba-token-agente-dev"; exit 1; }
valor="$(aleatorio 32 "$alfa36")"
[ "$(escanear "$tmp/prueba-aleatorio" .env.example "HP_AGENT_TOKEN=prueba-$valor")" = "0" ] \
  || { echo "FALLO: gitleaks marcó un valor prueba- aleatorio"; exit 1; }
[ "$(escanear "$tmp/sin-prefijo" .env.example "HP_AGENT_TOKEN=$valor")" = "$codigo_fuga" ] \
  || { echo "FALLO: gitleaks no marcó el mismo valor sin el prefijo prueba-"; exit 1; }

# 3. El workflow lo ejecuta sobre todo el historial.
[ -f "$wf" ] || { echo "FALLO: no existe .github/workflows/ci.yml"; exit 1; }
grep -Eq 'fetch-depth:[[:space:]]*0' "$wf" || { echo "FALLO: el workflow no usa fetch-depth: 0"; exit 1; }
grep -Eq 'gitleaks git' "$wf" || { echo "FALLO: el workflow no ejecuta gitleaks git"; exit 1; }
echo "OK AC-6"
