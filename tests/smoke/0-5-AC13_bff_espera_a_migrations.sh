#!/usr/bin/env bash
# AC-13 (historia 0.5): en `docker compose config`, `bff` está en la red `internal`, monta el volumen
# `logs`, no publica puertos y espera a `migrations` con `service_completed_successfully`.
# Además, con `docker compose up` y los valores de ejemplo, el contenedor bff arranca y sigue en marcha.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia

docker compose config --format json > config.json || fallo "docker compose config falla"

python3 -I - <<'PY'
import json, sys
def fallo(msg):
    print("FALLO: " + msg); sys.exit(1)
s = (json.load(open("config.json")).get("services") or {}).get("bff")
if s is None:
    fallo("el compose no define bff")
redes = s.get("networks") or {}
if "internal" not in redes:
    fallo(f"bff no está en la red internal (redes: {sorted(redes)})")
if not any(v.get("type") == "volume" and v.get("source") == "logs" for v in s.get("volumes") or []):
    fallo("bff no monta el volumen logs")
if s.get("ports"):
    fallo("bff publica puertos")
cond = ((s.get("depends_on") or {}).get("migrations") or {}).get("condition")
if cond != "service_completed_successfully":
    fallo(f"bff no espera a migrations con service_completed_successfully (condición: {cond})")
PY
docker compose up -d --build || fallo "el compose no arranca"
[ "$(esperar_migraciones)" = "0" ] || fallo "migrations no terminó con éxito"

bff=""
for _ in $(seq 1 30); do
  bff="$(docker compose ps -aq bff 2>/dev/null || true)"
  [ -n "$bff" ] && break
  sleep 2
done
[ -n "$bff" ] || fallo "no hay contenedor de bff"

# Tras unos segundos, bff sigue en marcha (no ha caído al arrancar).
sleep 10
estado="$(docker inspect -f '{{.State.Status}}' "$bff")"
reinicios="$(docker inspect -f '{{.RestartCount}}' "$bff")"
if [ "$estado" != "running" ] || [ "$reinicios" != "0" ]; then
  docker compose logs bff | tail -20
  fallo "bff no sigue en marcha (estado: $estado, reinicios: $reinicios)"
fi
echo "OK AC-13"
