#!/usr/bin/env bash
# AC-10c (historia 0.5): con cambios preparados en src/Holdpoint.Bff/ o src/Holdpoint.Domain/ y
# docs/openapi.yaml modificado sin preparar, el hook pre-commit rechaza el commit con
# «El contrato OpenAPI ha cambiado: revísalo y añádelo».
# Recorre también las filas de la matriz del hook: con el contrato añadido, y con un commit que solo
# toca docs/, el commit se acepta.
# Trabaja sobre un repositorio git temporal copiado del real; nunca toca el árbol real.
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
mensaje="El contrato OpenAPI ha cambiado: revísalo y añádelo"
fallos=0
fallo_fila() { echo "FALLO [$1]: $2"; fallos=$((fallos + 1)); }

tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT
cd "$raiz"
git ls-files -co --exclude-standard -z \
  | grep -zvE '^(poc|_bmad|_bmad-output|\.git)/' \
  | while IFS= read -r -d '' f; do
      [ -e "$f" ] || continue
      mkdir -p "$tmp/$(dirname "$f")"
      cp "$f" "$tmp/$f"
    done
cd "$tmp"

# Repositorio de prueba en una rama de tarea; los hooks se activan tras el commit inicial.
git init -q -b task/1-prueba-contrato
git config user.name "Prueba"
git config user.email "prueba@example.invalid"
git add -A
git commit -q -m "chore: estado inicial"
inicial="$(git rev-parse HEAD)"
git config core.hooksPath .githooks

# Vuelve al estado inicial, prepara un cambio en $2 y modifica docs/openapi.yaml; con $3 = «si», lo prepara.
preparar() {
  git reset -q --hard "$inicial"
  echo "// cambio de prueba" >> "$1"
  git add "$1"
  echo "# cambio de prueba" >> docs/openapi.yaml
  [ "$2" = "si" ] && git add docs/openapi.yaml
  return 0
}

# Fila: commit rechazado con el mensaje literal.
rechazado() {
  local fila="$1" salida
  if salida="$(git commit -m "feat: cambio de prueba" 2>&1)"; then
    fallo_fila "$fila" "el hook aceptó el commit"
  elif ! grep -qF "$mensaje" <<<"$salida"; then
    echo "$salida"
    fallo_fila "$fila" "el rechazo no da el mensaje «$mensaje»"
  else
    echo "OK [$fila]"
  fi
}

# Fila: commit aceptado.
aceptado() {
  local fila="$1" salida
  if salida="$(git commit -m "docs: cambio de prueba" 2>&1)"; then
    echo "OK [$fila]"
  else
    echo "$salida"
    fallo_fila "$fila" "el hook rechazó el commit"
  fi
}

preparar src/Holdpoint.Bff/Program.cs no;        rechazado "bff con el contrato sin añadir"
preparar src/Holdpoint.Domain/Enums/Role.cs no;  rechazado "Domain con el contrato sin añadir"
preparar src/Holdpoint.Bff/Program.cs si;        aceptado  "bff con el contrato añadido"
preparar docs/api.md no;                         aceptado  "solo docs/ con el contrato sin añadir"

[ "$fallos" -eq 0 ] || { echo "FALLO: $fallos filas no se cumplen"; exit 1; }
echo "OK AC-10c"
