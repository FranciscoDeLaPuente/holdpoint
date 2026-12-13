#!/usr/bin/env bash
# AC-1 (historia 0.3): en un clon limpio con la copia de .env.example, `docker compose up -d`
# desde la raíz deja postgres sano y migrations termina con código 0.
set -euo pipefail
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
preparar_copia

docker compose up -d

codigo="$(esperar_migraciones)"
[ "$codigo" = "0" ] || { docker compose logs migrations || true; fallo "migrations no terminó con código 0 (resultado: $codigo)"; }

id="$(docker compose ps -aq postgres)"
[ -n "$id" ] || fallo "no existe el contenedor postgres"
salud="$(docker inspect -f '{{.State.Health.Status}}' "$id")"
[ "$salud" = "healthy" ] || fallo "postgres no está sano (estado: $salud)"
cargar_entorno
roles="$(psql_admin "SELECT count(*) FROM pg_roles WHERE rolname IN ('hp_gateway', 'hp_bff')")"
[ "$roles" = "2" ] || fallo "no existen los roles hp_gateway y hp_bff (encontrados: $roles)"
fila="$(psql_admin "SELECT count(*) FROM public.schema_versions WHERE scriptname LIKE '%V001__roles.sql'")"
[ "$fila" = "1" ] || fallo "schema_versions no registra V001__roles.sql (filas: $fila)"
echo "OK AC-1"
