#!/usr/bin/env bash
# AC-1 (historia 1.1): con `sample-server` en el compose, `POST /internal/servers` con la clave de
# servicio, «Gestor de tareas», `http://sample-server:8080/mcp` y su token responde 201 { id }, y quedan
# una fila en `servers` con `tools_read_at` y cinco en `tools`, activas y con su clasificación.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia
cargar_entorno

docker compose config --format json > config.json || fallo "docker compose config falla"
python3 -I - <<'PY'
import json, sys
if "gateway" not in (json.load(open("config.json")).get("services") or {}):
    print("FALLO: el compose no define gateway"); sys.exit(1)
PY
docker compose up -d --build || fallo "el compose no arranca"
[ "$(esperar_migraciones)" = "0" ] || fallo "migrations no terminó con éxito"
esperar_postgres

red_internal="${COMPOSE_PROJECT_NAME}_internal"
cuerpo="$(printf '{"name":"Gestor de tareas","url":"http://sample-server:8080/mcp","credential":"%s"}' "$HP_SAMPLE_SERVER_TOKEN")"

respuesta=""
for _ in $(seq 1 30); do
  respuesta="$(docker run --rm --network "$red_internal" curlimages/curl:8.11.1 \
    -s -m 30 -w '\n%{http_code}' -X POST -H 'Content-Type: application/json' \
    -H "X-Holdpoint-Service-Key: ${HP_SERVICE_KEY}" -d "$cuerpo" \
    http://gateway:8090/internal/servers 2>/dev/null || true)"
  # curl imprime «000» si no llega a conectar: solo se sale con un código HTTP real.
  codigo="$(printf '%s' "$respuesta" | tail -n1)"
  case "$codigo" in ""|000) ;; *) break;; esac
  sleep 2
done
codigo="$(printf '%s' "$respuesta" | tail -n1)"
json="$(printf '%s' "$respuesta" | sed '$d')"
[ "$codigo" = "201" ] || fallo "el alta no responde 201 (respuesta: $codigo $json)"
printf '%s' "$json" | python3 -I -c 'import json,sys,uuid; uuid.UUID(json.load(sys.stdin)["id"])' \
  || fallo "la respuesta no trae un id: $json"

[ "$(psql_admin "SELECT count(*) FROM servers WHERE name = 'Gestor de tareas' AND tools_read_at IS NOT NULL")" = "1" ] \
  || fallo "no hay una fila en servers con tools_read_at"
[ "$(psql_admin "SELECT count(*) FROM tools WHERE is_active")" = "5" ] || fallo "no hay cinco herramientas activas"
esperado="archive_task=3 create_task=2 delete_task=3 edit_task=4 list_tasks=1"
real="$(psql_admin "SELECT string_agg(name || '=' || derived_classification, ' ' ORDER BY name) FROM tools")"
[ "$real" = "$esperado" ] || fallo "clasificación inesperada: $real (esperada: $esperado)"
echo "OK AC-1"
