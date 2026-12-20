#!/usr/bin/env bash
# AC-5 (historia 0.4): sample-server no es accesible desde el host ni desde la red `internal`,
# pero sí desde la red `servers` (control positivo: responde 401 sin token).
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia

docker compose up -d --build || fallo "sample-server no arranca"

red_servers="${COMPOSE_PROJECT_NAME}_servers"
red_internal="${COMPOSE_PROJECT_NAME}_internal"
docker network inspect "$red_servers" >/dev/null 2>&1 || fallo "no existe la red servers"

sonda() { # $1 = red, $2 = host (por defecto, el nombre del servicio); imprime el código HTTP o «fallo»
  docker run --rm --network "$1" curlimages/curl:8.11.1 \
    -s -o /dev/null -m 5 -w '%{http_code}' -X POST "http://${2:-sample-server}:8080/mcp" 2>/dev/null || echo "fallo"
}

# Positivo: desde `servers`, 401 sin token.
ok=""
for _ in $(seq 1 30); do
  ok="$(sonda "$red_servers")"
  [ "$ok" = "401" ] && break
  sleep 2
done
[ "$ok" = "401" ] || fallo "desde la red servers no responde 401 (respuesta: $ok)"

# Negativo 1: desde la red `internal`.
docker network inspect "$red_internal" >/dev/null 2>&1 || fallo "no existe la red internal"
r="$(sonda "$red_internal")"
case "$r" in fallo|000|000fallo) ;; *) fallo "desde la red internal se llega a sample-server ($r)";; esac
# Y también por IP: el nombre no se resuelve desde `internal`, así que se sondea la IP de la red `servers`.
ip="$(docker inspect -f "{{(index .NetworkSettings.Networks \"${red_servers}\").IPAddress}}" "$(docker compose ps -q sample-server)")"
[ -n "$ip" ] || fallo "no se obtiene la IP de sample-server en la red servers"
r="$(sonda "$red_internal" "$ip")"
case "$r" in fallo|000|000fallo) ;; *) fallo "desde la red internal se llega a sample-server por su IP ($r)";; esac

# Negativo 2: desde el host, nada publicado (ni en ejecución ni en la configuración).
contenedor="$(docker compose ps -q sample-server)"
[ -n "$contenedor" ] || fallo "no hay contenedor de sample-server"
enlaces="$(docker inspect -f '{{json .HostConfig.PortBindings}}' "$contenedor")"
case "$enlaces" in "{}"|"null") ;; *) fallo "sample-server tiene enlaces de puertos ($enlaces)";; esac
puertos="$(docker inspect -f '{{json .NetworkSettings.Ports}}' "$contenedor")"
case "$puertos" in *HostPort*) fallo "sample-server publica puertos en el host ($puertos)";; esac
docker compose config --format json > config.json || fallo "docker compose config falla"
python3 -I - <<'PY'
import json, sys
s = (json.load(open("config.json")).get("services") or {}).get("sample-server")
if s is None:
    print("FALLO: el compose no define sample-server"); sys.exit(1)
if s.get("ports"):
    print("FALLO: sample-server publica puertos en el compose"); sys.exit(1)
PY
echo "OK AC-5"
