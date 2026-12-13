#!/usr/bin/env bash
# AC-1 (historia 0.2): en un clon limpio, `dotnet build Holdpoint.sln` y `dotnet test` con el SDK
# de global.json (10.0.404) terminan sin errores y las pruebas corren con Microsoft Testing
# Platform y xUnit v3.
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

# Clon limpio: lo versionado y lo nuevo sin ignorar, sin carpetas ajenas a la solución.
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

[ -f Holdpoint.sln ] || { echo "FALLO: no existe Holdpoint.sln"; exit 1; }
[ -f global.json ] || { echo "FALLO: no existe global.json"; exit 1; }
grep -q '"version": *"10.0.404"' global.json || { echo "FALLO: global.json no fija el SDK 10.0.404"; exit 1; }
grep -q 'Microsoft.Testing.Platform' global.json || { echo "FALLO: global.json no fija el runner Microsoft.Testing.Platform"; exit 1; }
[ "$(dotnet --version)" = "10.0.404" ] || { echo "FALLO: el SDK en uso no es 10.0.404"; exit 1; }

dotnet build Holdpoint.sln

salida="$(dotnet test 2>&1)" || { echo "$salida"; echo "FALLO: dotnet test terminó con error"; exit 1; }
echo "$salida"

# MTP imprime «Test run summary»; xUnit v3 es el paquete xunit.v3 de los proyectos de prueba.
echo "$salida" | grep -q 'Test run summary' || { echo "FALLO: la salida no es la de Microsoft Testing Platform"; exit 1; }
grep -rq 'Include="xunit.v3"' --include='*.csproj' tests || { echo "FALLO: ningún proyecto de prueba usa xunit.v3"; exit 1; }
echo "OK AC-1"
