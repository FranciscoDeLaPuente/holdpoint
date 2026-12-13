#!/usr/bin/env bash
# AC-5 (historia 0.3): una fila escrita en la base sigue ahí tras `docker compose down` y `docker compose up -d`.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia
cargar_entorno

docker compose up -d
[ "$(esperar_migraciones)" = "0" ] || fallo "migrations no terminó bien en el primer arranque"
esperar_postgres

psql_admin "CREATE TABLE humo_persistencia (valor text); INSERT INTO humo_persistencia VALUES ('sigue-aqui')" >/dev/null

docker compose down
docker compose up -d
esperar_postgres

res="$(psql_admin "SELECT valor FROM humo_persistencia")"
[ "$res" = "sigue-aqui" ] || fallo "la fila no sobrevivió a down/up (leído: «$res»)"
echo "OK AC-5"
