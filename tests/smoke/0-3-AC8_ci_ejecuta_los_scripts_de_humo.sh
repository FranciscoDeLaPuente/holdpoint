#!/usr/bin/env bash
# AC-8 (historia 0.3): el trabajo de Linux de ci.yml ejecuta todos los scripts de tests/smoke/ sin
# ignorar fallos. (La confirmación con la ejecución real en GitHub es manual.)
set -euo pipefail
raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
wf="$raiz/.github/workflows/ci.yml"

[ -f "$wf" ] || { echo "FALLO: no existe ci.yml"; exit 1; }

# Recorre todos los scripts con el glob y ningún paso ignora el fallo.
grep -Eq 'for [a-z]+ in tests/smoke/\*\.sh' "$wf" || { echo "FALLO: el trabajo no recorre tests/smoke/*.sh"; exit 1; }
if grep -Eq 'continue-on-error:[[:space:]]*true|\|\|[[:space:]]*(true|:|exit 0)' "$wf"; then
  echo "FALLO: algún paso ignora los fallos"; exit 1
fi

# Los scripts de esta historia existen, así que el glob los ejecuta.
for n in 1 4 5 6 7; do
  ls "$raiz"/tests/smoke/0-3-AC${n}_*.sh >/dev/null 2>&1 || { echo "FALLO: falta el script de AC-$n"; exit 1; }
done
echo "OK AC-8"
