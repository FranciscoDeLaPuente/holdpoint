#!/usr/bin/env bash
# AC-7 (historia 0.3): cada variable secreta de la tabla de Despliegue existe en .env.example con un
# valor que empieza por `prueba-`, y el fichero de entorno local está en .gitignore.
set -euo pipefail
raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
ejemplo="$raiz/.env.example"

[ -f "$ejemplo" ] || { echo "FALLO: no existe .env.example"; exit 1; }

secretas=(POSTGRES_PASSWORD HP_GATEWAY_DB_PASSWORD HP_BFF_DB_PASSWORD HP_SERVICE_KEY
  HP_GATEWAY_CREDENTIAL_KEY HP_AGENTS__0__TOKEN
  HP_USERS__0__PASSWORD HP_USERS__1__PASSWORD HP_USERS__2__PASSWORD HP_USERS__3__PASSWORD
  HP_SAMPLE_SERVER_TOKEN)

for v in "${secretas[@]}"; do
  linea="$(grep -E "^${v}=" "$ejemplo" || true)"
  [ -n "$linea" ] || { echo "FALLO: falta $v en .env.example"; exit 1; }
  valor="${linea#*=}"
  valor="${valor%\"}"; valor="${valor#\"}"
  case "$valor" in
    prueba-*) ;;
    *) echo "FALLO: $v no empieza por prueba-"; exit 1 ;;
  esac
done

grep -qxF ".env" "$raiz/.gitignore" || { echo "FALLO: el fichero de entorno local no está en .gitignore"; exit 1; }
echo "OK AC-7"
