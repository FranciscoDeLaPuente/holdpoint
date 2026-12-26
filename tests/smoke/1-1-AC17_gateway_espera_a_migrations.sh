#!/usr/bin/env bash
# AC-17 (historia 1.1): en `docker compose config`, `gateway` está en las redes `internal` y `servers`,
# monta el volumen `logs`, publica solo 127.0.0.1:8080, no monta carpetas y espera a `migrations` con
# `service_completed_successfully`. Además, con `docker compose up`, el contenedor sigue en marcha.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia

docker compose config --format json > config.json || fallo "docker compose config falla"

python3 -I - <<'PY'
import json, sys
def fallo(msg):
    print("FALLO: " + msg); sys.exit(1)
s = (json.load(open("config.json")).get("services") or {}).get("gateway")
if s is None:
    fallo("el compose no define gateway")
redes = s.get("networks") or {}
for red in ("internal", "servers"):
    if red not in redes:
        fallo(f"gateway no está en la red {red} (redes: {sorted(redes)})")
volumenes = s.get("volumes") or []
if not any(v.get("type") == "volume" and v.get("source") == "logs" for v in volumenes):
    fallo("gateway no monta el volumen logs")
if any(v.get("type") == "bind" for v in volumenes):
    fallo("gateway monta carpetas")
puertos = s.get("ports") or []
if len(puertos) != 1:
    fallo(f"gateway debe publicar un solo puerto (publica {len(puertos)})")
p = puertos[0]
if p.get("host_ip") != "127.0.0.1" or str(p.get("published")) != "8080" or int(p.get("target")) != 8080:
    fallo(f"gateway no publica solo 127.0.0.1:8080 ({p})")
cond = ((s.get("depends_on") or {}).get("migrations") or {}).get("condition")
if cond != "service_completed_successfully":
    fallo(f"gateway no espera a migrations con service_completed_successfully (condición: {cond})")
PY
docker compose up -d --build || fallo "el compose no arranca"
[ "$(esperar_migraciones)" = "0" ] || fallo "migrations no terminó con éxito"

gw=""
for _ in $(seq 1 30); do
  gw="$(docker compose ps -aq gateway 2>/dev/null || true)"
  [ -n "$gw" ] && break
  sleep 2
done
[ -n "$gw" ] || fallo "no hay contenedor de gateway"

# Tras unos segundos, la gateway sigue en marcha (no ha caído al arrancar).
sleep 10
estado="$(docker inspect -f '{{.State.Status}}' "$gw")"
reinicios="$(docker inspect -f '{{.RestartCount}}' "$gw")"
if [ "$estado" != "running" ] || [ "$reinicios" != "0" ]; then
  docker compose logs gateway | tail -20
  fallo "gateway no sigue en marcha (estado: $estado, reinicios: $reinicios)"
fi
echo "OK AC-17"
