#!/usr/bin/env bash
# Ayudante común de los scripts de humo de la historia 0.3 (se «source»a; no se ejecuta solo).
# Trabaja sobre una copia temporal del repositorio, donde copia .env.example como fichero de
# entorno, con su propio nombre de proyecto de compose, y lo borra todo al acabar (down -v).
# Nunca toca el fichero de entorno local del repositorio.

raiz="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

fallo() { echo "FALLO: $*"; exit 1; }

# Crea la copia temporal (lo versionado y lo nuevo sin ignorar) y entra en ella.
preparar_copia() {
  command -v docker >/dev/null || fallo "docker no está instalado"
  tmp="$(mktemp -d)"
  export COMPOSE_PROJECT_NAME="hp-humo-$$"
  trap limpiar EXIT
  ( cd "$raiz" && git ls-files -co --exclude-standard -z \
      | grep -zvE '^(poc|_bmad|_bmad-output|\.git)/' \
      | while IFS= read -r -d '' f; do
          [ -e "$f" ] || continue
          mkdir -p "$tmp/$(dirname "$f")"
          cp "$f" "$tmp/$f"
        done )
  cd "$tmp"
  [ -f docker-compose.yml ] || fallo "no existe docker-compose.yml"
  [ -f .env.example ] || fallo "no existe .env.example"
  cp .env.example .env
}

limpiar() {
  if [ -n "${tmp:-}" ] && [ -d "$tmp" ]; then
    ( cd "$tmp" && docker compose down -v --rmi local --remove-orphans >/dev/null 2>&1 ) || true
    cd / && rm -rf "$tmp"
  fi
}

# Carga las variables de la copia en el entorno del script.
cargar_entorno() { set -a; . ./.env; set +a; }

# Espera hasta 300 s a que `migrations` haya terminado y devuelve su código de salida.
esperar_migraciones() {
  local id estado
  for _ in $(seq 1 150); do
    id="$(docker compose ps -aq migrations 2>/dev/null || true)"
    if [ -n "$id" ]; then
      estado="$(docker inspect -f '{{.State.Status}}' "$id")"
      if [ "$estado" = "exited" ]; then
        docker inspect -f '{{.State.ExitCode}}' "$id"
        return 0
      fi
    fi
    sleep 2
  done
  echo "timeout"
}

# Espera hasta 120 s a que postgres acepte conexiones.
esperar_postgres() {
  for _ in $(seq 1 60); do
    docker compose exec -T postgres pg_isready -h 127.0.0.1 -U "$POSTGRES_USER" -d "$POSTGRES_DB" >/dev/null 2>&1 && return 0
    sleep 2
  done
  fallo "postgres no llegó a estar disponible"
}

psql_admin() {
  docker compose exec -T postgres psql -U "$POSTGRES_USER" -d "$POSTGRES_DB" -v ON_ERROR_STOP=1 -Atc "$1"
}
