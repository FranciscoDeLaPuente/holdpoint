#!/usr/bin/env bash
# Matriz de AC-10a (historia 0.5): al compilar el bff en la CI (CI=true) o en un contenedor
# (DOTNET_RUNNING_IN_CONTAINER=true), no se escribe docs/openapi.yaml; si se escribiera, la prueba de
# contrato compararía el documento consigo mismo.
# Trabaja sobre una copia temporal del repositorio; nunca toca el árbol real.
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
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

# Compila con la variable $1=true (y sin la otra) y comprueba que el fichero sigue intacto.
no_escribe() {
  local variable="$1" otra="$2" centinela="contenido-ajeno-$$-$1"
  printf '%s\n' "$centinela" > docs/openapi.yaml
  if ! env -u "$otra" "$variable=true" dotnet build --no-incremental src/Holdpoint.Bff/Holdpoint.Bff.csproj >build.log 2>&1; then
    tail -20 build.log
    fallo_fila "$variable=true" "el bff no compila"
  elif [ "$(cat docs/openapi.yaml)" != "$centinela" ]; then
    fallo_fila "$variable=true" "la compilación escribió docs/openapi.yaml"
  else
    echo "OK [$variable=true]"
  fi
}

no_escribe CI DOTNET_RUNNING_IN_CONTAINER
no_escribe DOTNET_RUNNING_IN_CONTAINER CI

[ "$fallos" -eq 0 ] || { echo "FALLO: $fallos filas no se cumplen"; exit 1; }
echo "OK matriz AC-10a"
