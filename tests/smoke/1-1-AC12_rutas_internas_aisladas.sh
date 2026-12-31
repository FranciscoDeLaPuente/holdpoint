#!/usr/bin/env bash
# AC-12 (historia 1.1): con la gateway en el compose, `:8090` no responde desde el host,
# `/internal/servers` por `:8080` responde 404 y por `:8090` desde la red `internal`,
# sin clave de servicio o con una errónea, responde 401.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia

docker compose config --format json > config.json || fallo "docker compose config falla"
python3 -I - <<'PY'
import json, sys
if "gateway" not in (json.load(open("config.json")).get("services") or {}):
    print("FALLO: el compose no define gateway"); sys.exit(1)
PY
docker compose up -d --build || fallo "el compose no arranca"
[ "$(esperar_migraciones)" = "0" ] || fallo "migrations no terminó con éxito"

red_internal="${COMPOSE_PROJECT_NAME}_internal"

sonda() { # $1 = red, $2 = host:puerto, $3.. = opciones extra de curl; imprime el código HTTP o «fallo»
  local red="$1" destino="$2"; shift 2
  docker run --rm --network "$red" curlimages/curl:8.11.1 \
    -s -o /dev/null -m 5 -w '%{http_code}' -X POST -H 'Content-Type: application/json' -d '{}' "$@" \
    "http://${destino}/internal/servers" 2>/dev/null || echo "fallo"
}

# Positivo (la gateway está viva): sin clave, 401 por :8090 desde internal.
r=""
for _ in $(seq 1 30); do
  r="$(sonda "$red_internal" gateway:8090)"
  [ "$r" = "401" ] && break
  sleep 2
done
[ "$r" = "401" ] || fallo "sin clave por :8090 desde internal no responde 401 (respuesta: $r)"

# Con una clave errónea, también 401.
r="$(sonda "$red_internal" gateway:8090 -H 'X-Holdpoint-Service-Key: clave-erronea')"
[ "$r" = "401" ] || fallo "con clave errónea por :8090 no responde 401 (respuesta: $r)"

# Por :8080 (el puerto publicado), la ruta interna no existe: 404.
r="$(sonda "$red_internal" gateway:8080)"
[ "$r" = "404" ] || fallo "por :8080 no responde 404 (respuesta: $r)"

# Desde el host, :8090 no responde.
if curl -s -o /dev/null -m 5 -X POST "http://127.0.0.1:8090/internal/servers" 2>/dev/null; then
  fallo "desde el host responde :8090"
fi
puertos="$(docker inspect -f '{{json .NetworkSettings.Ports}}' "$(docker compose ps -q gateway)")"
case "$puertos" in *'"8090/tcp":[{'*) fallo "gateway publica :8090 en el host ($puertos)";; esac
echo "OK AC-12"
