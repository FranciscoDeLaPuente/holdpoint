#!/usr/bin/env bash
# AC-5 (historia 0.2): .github/workflows/ci.yml se ejecuta en push, compila y prueba en
# ubuntu-latest y windows-latest, y ningún paso de prueba ignora los fallos.
set -euo pipefail

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
wf="$raiz/.github/workflows/ci.yml"

[ -f "$wf" ] || { echo "FALLO: no existe .github/workflows/ci.yml"; exit 1; }

grep -Eq '^on:|^"on":' "$wf" || { echo "FALLO: el workflow no declara 'on:'"; exit 1; }
grep -Eq '^[[:space:]]+push:|^on:[[:space:]]*\[?.*push' "$wf" || { echo "FALLO: no se ejecuta en push"; exit 1; }
grep -q 'ubuntu-latest' "$wf" || { echo "FALLO: falta ubuntu-latest"; exit 1; }
grep -q 'windows-latest' "$wf" || { echo "FALLO: falta windows-latest"; exit 1; }
grep -Eq 'dotnet build' "$wf" || { echo "FALLO: no compila (dotnet build)"; exit 1; }
grep -Eq 'dotnet test' "$wf" || { echo "FALLO: no prueba (dotnet test)"; exit 1; }

# Los fallos no se ignoran: ni continue-on-error ni `|| true` ni `|| exit 0`.
if grep -Eq 'continue-on-error:[[:space:]]*true|\|\|[[:space:]]*(true|:|exit 0)' "$wf"; then
  echo "FALLO: algún paso ignora los fallos"
  exit 1
fi
echo "OK AC-5"
