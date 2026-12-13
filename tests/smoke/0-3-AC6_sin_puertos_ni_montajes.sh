#!/usr/bin/env bash
# AC-6 (historia 0.3): en `docker compose config`, ningún servicio publica puertos salvo
# gateway:8080 y panel:8081, y ninguno monta carpetas del proyecto.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia

docker compose config --format json > config.json || fallo "docker compose config falla"

python3 -I - "$tmp" <<'PY'
import json, sys
raiz = sys.argv[1]
cfg = json.load(open("config.json"))
servicios = cfg.get("services") or {}
if not servicios:
    print("FALLO: el compose no define servicios"); sys.exit(1)
permitidos = {"gateway": {8080}, "panel": {8081}}
for nombre, s in servicios.items():
    for p in s.get("ports") or []:
        pub = p.get("published")
        if pub is None or int(pub) not in permitidos.get(nombre, set()):
            print(f"FALLO: {nombre} publica el puerto {pub}"); sys.exit(1)
    for v in s.get("volumes") or []:
        if v.get("type") == "bind":
            print(f"FALLO: {nombre} monta la carpeta {v.get('source')}"); sys.exit(1)
        if (v.get("source") or "").startswith(raiz):
            print(f"FALLO: {nombre} monta una ruta del proyecto: {v.get('source')}"); sys.exit(1)
PY
echo "OK AC-6"
