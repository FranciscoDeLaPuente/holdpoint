#!/usr/bin/env bash
# AC-4 (historia 0.3): con un volumen pgdata nuevo, la base de datos usa UTF8 y el proveedor ICU con `und`.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia
cargar_entorno

docker compose up -d postgres
esperar_postgres

# datlocprovider 'i' = ICU. En PostgreSQL 18 la configuración regional ICU está en datlocale.
res="$(psql_admin "SELECT pg_encoding_to_char(encoding) || '|' || datlocprovider::text || '|' || datlocale FROM pg_database WHERE datname = current_database()")"
[ "$res" = "UTF8|i|und" ] || fallo "se esperaba «UTF8|i|und» y la base tiene «$res»"
echo "OK AC-4"
