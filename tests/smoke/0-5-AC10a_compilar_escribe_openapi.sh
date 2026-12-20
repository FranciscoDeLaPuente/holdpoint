#!/usr/bin/env bash
# AC-10a (historia 0.5): con docs/openapi.yaml distinto del generado, al compilar el bff fuera de la CI
# y de un contenedor, el fichero queda con el documento generado, en YAML y OpenAPI 3.1.
# Trabaja sobre una copia temporal del repositorio; nunca toca el árbol real.
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
fallo() { echo "FALLO: $*"; exit 1; }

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

# Un contenido que no es el generado.
centinela="contenido-ajeno-$$"
printf '%s\n' "$centinela" > docs/openapi.yaml

# Fuera de la CI y de un contenedor.
env -u CI -u DOTNET_RUNNING_IN_CONTAINER dotnet build src/Holdpoint.Bff/Holdpoint.Bff.csproj \
  || fallo "el bff no compila"

[ -f docs/openapi.yaml ] || fallo "no existe docs/openapi.yaml tras compilar"
grep -q "$centinela" docs/openapi.yaml && fallo "la compilación no reescribió docs/openapi.yaml"
# YAML (no JSON) y OpenAPI 3.1.
primera="$(grep -v '^\s*$' docs/openapi.yaml | head -1)"
[[ "$primera" == \{* ]] && fallo "docs/openapi.yaml está en JSON, no en YAML"
grep -Eq "^openapi: ['\"]?3\.1\.[0-9]+['\"]?\s*$" docs/openapi.yaml || fallo "docs/openapi.yaml no es OpenAPI 3.1"
grep -Eq "^\s+['\"]?/api/auth/login['\"]?:" docs/openapi.yaml || fallo "docs/openapi.yaml no es el documento del bff"
# Lo que escribe la compilación es lo que compara la prueba de contrato (AC-10b), sin reescribirlo.
salida="$(env -u CI -u DOTNET_RUNNING_IN_CONTAINER -u HP_UPDATE_OPENAPI \
  dotnet test --project tests/Holdpoint.Bff.Tests -- --filter-method '*AC10b*' 2>&1)" \
  || { echo "$salida" | grep -v '^  {"@t"' | tail -30; fallo "la prueba de contrato no acepta el fichero que escribe la compilación"; }
echo "$salida" | grep -Eq 'succeeded: *[1-9]' || { echo "$salida" | tail -20; fallo "no se ejecutó la prueba de contrato AC10b"; }
echo "OK AC-10a"
