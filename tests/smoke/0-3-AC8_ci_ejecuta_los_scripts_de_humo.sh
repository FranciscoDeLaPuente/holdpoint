#!/usr/bin/env bash
# AC-8 (historia 0.3): los humos tienen su propio workflow, humo.yml, que solo se dispara con
# pull_request hacia main (decisión de Francisco, 2026-12-20: el push de la épica no los ejecuta y,
# si alguno falla, se corrige antes de integrar). Su trabajo «Humo (Linux)» ejecuta todos los scripts
# de tests/smoke/ sin ignorar fallos, y ci.yml (cada push) ya no los recorre. (La confirmación con la
# ejecución real en GitHub es manual.)
set -euo pipefail
raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
wf="$raiz/.github/workflows/humo.yml"
ci="$raiz/.github/workflows/ci.yml"

[ -f "$wf" ] || { echo "FALLO: no existe humo.yml"; exit 1; }
[ -f "$ci" ] || { echo "FALLO: no existe ci.yml"; exit 1; }

# Disparador, trabajo y bucle, leídos de la estructura YAML (en PyYAML, «on» se lee como True).
python3 -I - "$wf" <<'PY'
import sys, yaml

def falla(msg):
    print("FALLO: " + msg)
    sys.exit(1)

doc = yaml.safe_load(open(sys.argv[1], encoding="utf-8"))
on = doc.get("on", doc.get(True))
if not isinstance(on, dict):
    falla("humo.yml no declara sus disparadores como un mapa")
if "push" in on:
    falla("humo.yml se dispara con push")
if set(on) != {"pull_request"}:
    falla("humo.yml debe dispararse solo con pull_request, y se dispara con: " + ", ".join(map(str, on)))
if (on["pull_request"] or {}).get("branches") != ["main"]:
    falla("el pull_request de humo.yml no es solo hacia main")

jobs = [j for j in (doc.get("jobs") or {}).values() if j.get("name") == "Humo (Linux)"]
if len(jobs) != 1:
    falla("humo.yml no tiene exactamente un trabajo llamado «Humo (Linux)»")
job = jobs[0]
if job.get("runs-on") != "ubuntu-latest":
    falla("el trabajo «Humo (Linux)» no corre en ubuntu-latest")
if "if" in job:
    falla("el trabajo «Humo (Linux)» lleva un if que puede saltarlo")
if job.get("continue-on-error") not in (None, False):
    falla("el trabajo «Humo (Linux)» ignora los fallos")
pasos = job.get("steps") or []
if any("if" in p for p in pasos):
    falla("algún paso de «Humo (Linux)» lleva un if que puede saltarlo")
if any(p.get("continue-on-error") not in (None, False) for p in pasos):
    falla("algún paso ignora los fallos (continue-on-error)")
import re
if not any(re.search(r"for [a-z]+ in tests/smoke/\*\.sh", p.get("run", "")) for p in pasos):
    falla("el trabajo no recorre tests/smoke/*.sh")
PY

# Ningún paso ignora el fallo, ni siquiera con un truco de shell.
if grep -Eq 'continue-on-error:[[:space:]]*true|\|\|[[:space:]]*(true|:|exit 0)' "$wf"; then
  echo "FALLO: algún paso de humo.yml ignora los fallos"; exit 1
fi

# ci.yml (cada push) ya no ejecuta los humos.
if grep -Eq 'tests/smoke/\*\.sh' "$ci"; then
  echo "FALLO: ci.yml aún recorre tests/smoke/*.sh"; exit 1
fi

# Los scripts de esta historia existen, así que el glob los ejecuta.
for n in 1 4 5 6 7; do
  ls "$raiz"/tests/smoke/0-3-AC${n}_*.sh >/dev/null 2>&1 || { echo "FALLO: falta el script de AC-$n"; exit 1; }
done
echo "OK AC-8"
