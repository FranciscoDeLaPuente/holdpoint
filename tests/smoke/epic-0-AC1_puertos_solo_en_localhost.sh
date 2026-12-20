#!/usr/bin/env bash
# AC-1 (revisión de la épica 0): en `docker compose config`, todo puerto publicado lleva `host_ip`
# 127.0.0.1. Antes de la comprobación real ejecuta siempre una autoprueba de la función de
# comprobación con composes mínimos (filas de la matriz): puertos en todas las interfaces, sin
# puerto de anfitrión, con perfil inactivo y con `network_mode: host` (debe rechazarlos) y en
# 127.0.0.1 (debe aceptarlo). Siempre se usa `-f` y `--profile '*'`, sin heredar del entorno.
set -euo pipefail
unset COMPOSE_FILE COMPOSE_PROFILES COMPOSE_PATH_SEPARATOR
. "$(dirname "${BASH_SOURCE[0]}")/lib/comun.sh"
command -v docker >/dev/null || fallo "docker no está instalado"

# Devuelve 0 si el JSON de `docker compose config` cumple AC-1; si no, 1 con el motivo en stderr.
comprobar() {
  python3 -I - "$1" <<'PY'
import json, sys
cfg = json.load(open(sys.argv[1]))
servicios = cfg.get("services") or {}
if not servicios:
    print("el compose no define servicios", file=sys.stderr); sys.exit(1)
publicados = 0
for nombre, s in servicios.items():
    if s.get("network_mode") == "host":
        print(f"{nombre} usa network_mode: host (se salta la publicación de puertos)", file=sys.stderr)
        sys.exit(1)
    for p in s.get("ports") or []:
        # Sin `published` (p. ej. "8081") Docker lo publica en un puerto efímero en todas las
        # interfaces: no se salta, también debe llevar host_ip 127.0.0.1.
        publicados += 1
        ip = p.get("host_ip")
        if ip != "127.0.0.1":
            print(f"{nombre} publica el puerto {p.get('published') or p.get('target')} en {ip or 'todas las interfaces'}", file=sys.stderr)
            sys.exit(1)
if publicados == 0:
    print("el compose no publica ningún puerto", file=sys.stderr); sys.exit(1)
PY
}

# Autoprueba: genera un compose mínimo y devuelve el resultado de comprobar(). $1 es el puerto,
# $2 (opcional) líneas extra del servicio (perfil, network_mode), con su sangría.
con_compose() {
  local d; d="$(mktemp -d)"
  printf 'services:\n  panel:\n    image: busybox\n%s' "${2:-}" > "$d/docker-compose.yml"
  [ -z "$1" ] || printf '    ports:\n      - "%s"\n' "$1" >> "$d/docker-compose.yml"
  ( cd "$d" && docker compose -f docker-compose.yml --profile '*' config --format json > config.json 2>/dev/null ) \
    || { rm -rf "$d"; fallo "autoprueba: docker compose config falla con el puerto '$1'"; }
  local r=0; comprobar "$d/config.json" 2>/dev/null || r=$?
  rm -rf "$d"; return $r
}

if con_compose "8081:8081"; then fallo "autoprueba: se acepta 8081:8081 (todas las interfaces)"; fi
if con_compose "0.0.0.0:8081:8081"; then fallo "autoprueba: se acepta 0.0.0.0:8081:8081"; fi
if con_compose "8081"; then fallo "autoprueba: se acepta 8081 sin puerto de anfitrión (efímero, todas las interfaces)"; fi
if con_compose "8081:8081" $'    profiles: ["extra"]\n'; then fallo "autoprueba: se acepta un puerto abierto con perfil inactivo"; fi
if con_compose "" $'    network_mode: host\n'; then fallo "autoprueba: se acepta network_mode: host"; fi
con_compose "127.0.0.1:8081:8081" || fallo "autoprueba: se rechaza 127.0.0.1:8081:8081"

# Comprobación real sobre el compose del repositorio (todos los perfiles, sin variables heredadas).
preparar_copia
docker compose -f docker-compose.yml --profile '*' config --format json > config.json || fallo "docker compose config falla"
comprobar config.json || fallo "hay puertos publicados fuera de 127.0.0.1 o network_mode: host"
echo "OK AC-1"
